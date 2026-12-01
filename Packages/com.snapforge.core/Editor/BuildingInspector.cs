using System.Collections.Generic;
using SnapForge.Geometry;
using UnityEditor;
using UnityEngine;

namespace SnapForge.Editor
{
    /// <summary>Inspector for Building: floor list, selected segment thickness, node unlinking, the selected opening and the selected stair.</summary>
    [CustomEditor(typeof(Building))]
    public class BuildingInspector : UnityEditor.Editor
    {
        bool showRaw;

        /// <summary>
        /// Set by the optional ProBuilder assembly (only when com.unity.probuilder is installed): asks for confirmation
        /// and converts the floor at the given index. Null: no "Convert to ProBuilder" button.
        /// </summary>
        public static System.Action<Building, int> ConvertFloorHandler;

        /// <summary>Name of the saved object a converted floor becomes.</summary>
        public static string ConvertedName(int floorIndex) => "Floor " + floorIndex + " (ProBuilder)";

        /// <summary>
        /// Deletes the converted object of the floor (if any) and returns the floor to parametric generation, with Undo.
        /// No confirmation: callers ask first.
        /// </summary>
        public static void Unconvert(Building b, int floorIndex)
        {
            if (b == null || floorIndex < 0 || floorIndex >= b.data.floors.Count) return;
            var f = b.data.floors[floorIndex];
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            foreach (var m in b.GetComponentsInChildren<ConvertedFloorMarker>(true))
                if (m != null && m.floorId == f.id) Undo.DestroyObjectImmediate(m.gameObject);
            BuildingEditorUtil.Mutate(b, "Regenerate Floor", floorIndex, () => b.convertedFloors.Remove(f.id));
            Undo.CollapseUndoOperations(group);
        }

        // Cached once per Layout pass (OpeningLayout.Compute solves the wall joins).
        Dictionary<string, List<OpeningRect>> openingLayout;
        FloorData openingLayoutFloor;

        // Stair whose "Auto Fix" found nothing; cleared by any change of selection or data.
        string autoFixFailedStairId;
        StairValidation stairValidation;
        string stairValidationId;

        void OnEnable()
        {
            WallSelection.Changed += Repaint;
            OpeningSelection.Changed += Repaint;
            StairSelection.Changed += OnStairSelectionChanged;
            Undo.undoRedoPerformed += OnStairSelectionChanged;
        }

        void OnDisable()
        {
            WallSelection.Changed -= Repaint;
            OpeningSelection.Changed -= Repaint;
            StairSelection.Changed -= OnStairSelectionChanged;
            Undo.undoRedoPerformed -= OnStairSelectionChanged;
        }

        void OnStairSelectionChanged()
        {
            autoFixFailedStairId = null;
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            var b = (Building)target;
            if (b.data == null) return;
            var data = b.data;

            EditorGUI.BeginChangeCheck();
            GUI.enabled = !b.baked;
            var lib = (MaterialLibrary)EditorGUILayout.ObjectField("Library", b.library, typeof(MaterialLibrary), false);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(b, "Library");
                b.library = lib;
                b.MarkDirty();
                EditorUtility.SetDirty(b);
            }
            GUI.enabled = true;
            EditorGUILayout.Space();

            if (b.baked)
            {
                MeshBaker.DrawBakedControls(b);
                return; // no edits while baked
            }
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                if (GUILayout.Button("Bake Meshes")) MeshBaker.ConfirmAndBake(b);
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Floors", EditorStyles.boldLabel);
            int active = BuildingEditorUtil.ActiveFloorIndex(b);
            for (int i = 0; i < data.floors.Count; i++)
            {
                var f = data.floors[i];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool isActive = i == active;
                        if (GUILayout.Toggle(isActive, GUIContent.none, EditorStyles.radioButton, GUILayout.Width(16)) && !isActive)
                            BuildingOverlay.SetActiveFloor(b, i);
                        EditorGUI.BeginChangeCheck();
                        string n = EditorGUILayout.DelayedTextField(f.name);
                        if (EditorGUI.EndChangeCheck())
                            BuildingEditorUtil.Mutate(b, "Floor Name", i, () => f.name = n);
                        EditorGUILayout.LabelField("y = " + f.elevation.ToString("0.##") + " m", GUILayout.Width(80));
                    }

                    EditorGUI.BeginChangeCheck();
                    float h = EditorGUILayout.DelayedFloatField("Height", f.height);
                    if (EditorGUI.EndChangeCheck()) BuildingOverlay.SetFloorHeight(b, i, h);

                    EditorGUI.BeginChangeCheck();
                    float slab = EditorGUILayout.DelayedFloatField("Slab", f.slabThickness);
                    if (EditorGUI.EndChangeCheck())
                        BuildingEditorUtil.Mutate(b, "Slab Thickness", -1, () => f.slabThickness = Mathf.Max(0.01f, slab));

                    if (b.IsConverted(i))
                    {
                        EditorGUILayout.HelpBox("Converted floor: no longer generated from the data.", MessageType.Info);
                        if (GUILayout.Button("Regenerate")
                            && EditorUtility.DisplayDialog("Regenerate",
                                "This deletes the converted object \"" + ConvertedName(i) + "\" and its changes. Continue?",
                                "Regenerate", "Cancel"))
                        {
                            Unconvert(b, i);
                            GUIUtility.ExitGUI();
                        }
                    }
                    else if (ConvertFloorHandler != null && GUILayout.Button("Convert to ProBuilder"))
                    {
                        ConvertFloorHandler(b, i);
                        GUIUtility.ExitGUI();
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Floor")) BuildingOverlay.AddFloor(b);
                using (new EditorGUI.DisabledScope(data.floors.Count <= 1))
                    if (GUILayout.Button("− Floor")) BuildingOverlay.RemoveTopFloor(b);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Selection (Walls Tool)", EditorStyles.boldLabel);
            var selFloor = WallSelection.Floor(b);
            int selIndex = selFloor != null ? data.floors.IndexOf(selFloor) : -1;
            var seg = WallSelection.Segment(b);
            var node = WallSelection.Node(b);

            if (seg != null)
            {
                EditorGUI.BeginChangeCheck();
                float t = EditorGUILayout.DelayedFloatField("Wall Thickness", seg.thickness);
                if (EditorGUI.EndChangeCheck())
                    BuildingEditorUtil.Mutate(b, "Wall Thickness", selIndex, () => seg.thickness = Mathf.Max(0.01f, t));
                EditorGUI.BeginChangeCheck();
                float wh = EditorGUILayout.DelayedFloatField("Height", seg.Height(selFloor));
                if (EditorGUI.EndChangeCheck() && !float.IsNaN(wh))
                {
                    string hSegId = seg.id;
                    float fh = selFloor.height;
                    BuildingEditorUtil.Mutate(b, "Wall Height", selIndex, () =>
                    {
                        var s2 = selFloor.GetSegment(hSegId);
                        if (s2 != null) WallTool.ApplyHeight(s2, WallTool.SnapHeight(wh, fh, true), fh);
                    });
                }
                EditorGUILayout.HelpBox("0 = edge without a wall (walkway/balcony)", MessageType.None);
                MaterialFields(b, selFloor, selIndex, "Wall Materials",
                    ("Left Side", seg.id + "/L"), ("Right Side", seg.id + "/R"),
                    ("Ends", seg.id + "/start"), ("Top", seg.id + "/top"));
                if (GUILayout.Button("Remove Wall"))
                {
                    string segId = seg.id;
                    BuildingEditorUtil.Mutate(b, "Remove Wall", selIndex, () => data.RemoveWall(selFloor, segId));
                    WallSelection.Clear();
                    GUIUtility.ExitGUI();
                }
            }
            else if (node != null)
            {
                EditorGUILayout.LabelField("Node", node.position.ToString("0.00"));
                bool linked = BuildingEditorUtil.IsLinked(data, node.id);
                using (new EditorGUI.DisabledScope(!linked))
                    if (GUILayout.Button("Unlink Node"))
                        BuildingEditorUtil.Mutate(b, "Unlink Node", -1, () => data.UnlinkNode(selFloor, node.id));
                if (!linked) EditorGUILayout.HelpBox("The node is not linked to other floors.", MessageType.None);
            }
            else
            {
                EditorGUILayout.HelpBox("Select a node (click) or a wall (Shift+click) with the Walls tool.", MessageType.None);
            }

            DrawOpeningSection(b);
            DrawOpeningMaterials(b);
            DrawStairSection(b);
            DrawStairMaterials(b);

            EditorGUILayout.Space();
            showRaw = EditorGUILayout.Foldout(showRaw, "Data (Advanced)");
            if (showRaw) DrawDefaultInspector();
        }

        static void MaterialFields(Building b, FloorData f, int fi, string title, params (string label, string key)[] faces)
        {
            if (f == null) return;
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            var data = b.data;
            foreach (var (label, key) in faces)
            {
                EditorGUI.BeginChangeCheck();
                var m = (Material)EditorGUILayout.ObjectField(label, FaceMaterialRules.Get(data, f, key), typeof(Material), false);
                if (EditorGUI.EndChangeCheck())
                    BuildingEditorUtil.Mutate(b, "Face Material", fi, () => FaceMaterialRules.Set(data, f, key, m));
            }
        }

        static void DrawOpeningMaterials(Building b)
        {
            var f = OpeningSelection.Floor(b);
            var (_, o) = OpeningSelection.Find(b);
            if (f == null || o == null) return;
            MaterialFields(b, f, b.data.floors.IndexOf(f), "Opening Materials", ("Jamb", o.id + "/jamb"));
        }

        static void DrawStairMaterials(Building b)
        {
            var s = StairSelection.Find(b);
            if (s == null) return;
            int from = b.data.FloorIndex(s.fromFloorId);
            if (from < 0) return;
            string k = "stair:" + s.id + "/";
            MaterialFields(b, b.data.floors[from], from, "Stair Materials",
                ("Tread", k + "tread"), ("Riser", k + "riser"), ("Side", k + "side"),
                ("Landing", k + "landing"), ("Railing", k + "rail"));
        }

        void DrawOpeningSection(Building b)
        {
            if (Event.current.type == EventType.Layout) OpeningSelection.Validate();
            var f = OpeningSelection.Floor(b);
            var (seg, o) = OpeningSelection.Find(b);
            if (f == null || o == null) return;

            // Indices are found again every time: Undo/Redo replaces the data objects.
            var data = b.data;
            int fi = data.floors.IndexOf(f);
            int si = f.segments.IndexOf(seg);
            int oi = seg.openings.IndexOf(o);
            if (fi < 0 || si < 0 || oi < 0) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Selected Opening", EditorStyles.boldLabel);

            if (openingLayout == null || openingLayoutFloor != f || Event.current.type == EventType.Layout)
            {
                openingLayout = OpeningLayout.Compute(f);
                openingLayoutFloor = f;
            }
            if (openingLayout.TryGetValue(seg.id, out var rects))
                foreach (var r in rects)
                    if (r.opening == o && !r.valid)
                        EditorGUILayout.HelpBox("Does not fit: " + OpeningPlacement.IssueText(r.issue) +
                            ". The wall is not cut and the opening is not generated until it is valid.", MessageType.Warning);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Id",
                    "Opening identifier. From code: building.FindDoor(id) returns the generated door."));
                EditorGUILayout.SelectableLabel(o.id, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (GUILayout.Button("Copy Id", GUILayout.Width(72))) EditorGUIUtility.systemCopyBuffer = o.id;
            }

            // Type changes go through OpeningPlacement.SetType: a door always gets sill 0.
            EditorGUI.BeginChangeCheck();
            var newType = (OpeningType)EditorGUILayout.EnumPopup("Type", o.type);
            if (EditorGUI.EndChangeCheck() && newType != o.type)
                OpeningPlacement.SetType(b, fi, o.id, newType);

            serializedObject.Update();
            var p = serializedObject.FindProperty(
                $"data.floors.Array.data[{fi}].segments.Array.data[{si}].openings.Array.data[{oi}]");
            if (p == null) return;

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(p.FindPropertyRelative("width"), new GUIContent("Width"));
            EditorGUILayout.PropertyField(p.FindPropertyRelative("height"), new GUIContent("Height"));
            var kind = o.type;
            if (OpeningPlacement.HasSill(kind))
                EditorGUILayout.PropertyField(p.FindPropertyRelative("sill"), new GUIContent("Sill"));
            EditorGUILayout.PropertyField(p.FindPropertyRelative("center"),
                new GUIContent("Center", "Meters from the wall's start node."));

            if (kind == OpeningType.Door) DrawDoor(p.FindPropertyRelative("door"));
            else if (kind == OpeningType.Window)
                EditorGUILayout.PropertyField(p.FindPropertyRelative("windowPrefab"), new GUIContent("Window Prefab",
                    "Empty: default frame and glass."));

            if (EditorGUI.EndChangeCheck() && serializedObject.ApplyModifiedProperties())
                b.MarkDirty(fi);

            if (GUILayout.Button("Delete Opening"))
            {
                OpeningPlacement.Remove(b, fi, o.id);
                OpeningSelection.Clear();
                GUIUtility.ExitGUI();
            }
        }

        void DrawStairSection(Building b)
        {
            if (Event.current.type == EventType.Layout) StairSelection.Validate();
            var s = StairSelection.Find(b);
            if (s == null) return;
            var data = b.data;
            int from = data.FloorIndex(s.fromFloorId);
            string sid = s.id;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Selected Stair", EditorStyles.boldLabel);

            StairFloat(b, from, sid, "Width", "Stair Width", s.width, (st, v) => st.width = v, "Between 0.6 and 3 m.");
            StairFloat(b, from, sid, "Target Riser", "Stair Riser", s.riserTarget, (st, v) => st.riserTarget = v,
                "Desired step height (0.12–0.20 m). The actual height splits the floor height into equal steps.");
            StairFloat(b, from, sid, "Tread", "Stair Tread", s.tread, (st, v) => st.tread = v, "Depth of each step (0.25–0.32 m).");
            StairToggle(b, from, sid, "Left Railing", "Stair Railing", s.railLeft, (st, v) => st.railLeft = v);
            StairToggle(b, from, sid, "Right Railing", "Stair Railing", s.railRight, (st, v) => st.railRight = v);
            StairToggle(b, from, sid, "Collision Ramp", "Stair Ramp", s.collisionRamp, (st, v) => st.collisionRamp = v,
                "An invisible ramp acts as the floor when climbing and descending; the steps have no collision of their own.");

            EditorGUILayout.LabelField("Hole", EditorStyles.miniBoldLabel);
            StairFloat(b, from, sid, "Headroom", "Stair Headroom", s.headroom, (st, v) => st.headroom = v,
                "Headroom the hole guarantees at its edge (1.5–4 m). Raise it for taller characters.");
            StairFloat(b, from, sid, "Hole Margin", "Hole Margin", s.holeMargin, (st, v) => st.holeMargin = v,
                "Extra meters the hole extends toward the stair start and widens on each side (0–1 m).");
            EditorGUILayout.LabelField("Character up to " + (s.headroom - StairLayout.CharacterMargin).ToString("0.00") + " m", EditorStyles.miniLabel);

            // Validated here once per Layout pass, so the panel is current right after an edit (the renderer's
            // StairValidations only catch up at its next regeneration).
            if (stairValidation == null || stairValidationId != sid || Event.current.type == EventType.Layout)
            {
                stairValidation = StairValidator.Validate(data, s);
                stairValidationId = sid;
            }
            var v0 = stairValidation;
            var L = v0.layout;
            bool ok = L != null && L.ok;
            EditorGUILayout.LabelField("Steps", ok ? L.risers.ToString() : "—");
            EditorGUILayout.LabelField("Actual Riser", ok ? L.riser.ToString("0.000") + " m" : "—");
            EditorGUILayout.LabelField("Length", ok ? L.runLength.ToString("0.00") + " m" : "—");

            int pi = StairSelection.pointIndex;
            if (pi >= 0 && pi < s.route.Count)
            {
                EditorGUILayout.LabelField("Selected Point", (pi + 1) + " de " + s.route.Count);
                int kind = s.route[pi].kind == StairPointKind.Smooth ? 1 : 0;
                EditorGUI.BeginChangeCheck();
                int nk = EditorGUILayout.Popup("Point Type", kind, new[] { "Corner", "Curve" });
                if (EditorGUI.EndChangeCheck() && nk != kind)
                {
                    var k = nk == 1 ? StairPointKind.Smooth : StairPointKind.Corner;
                    BuildingEditorUtil.Mutate(b, "Stair Point Type", from, () => data.SetStairPointKind(sid, pi, k));
                    autoFixFailedStairId = null;
                }
            }

            if (!v0.Valid)
            {
                EditorGUILayout.HelpBox(StairIssueText.Join(v0.issues), MessageType.Warning);
                if (StairAutoFix.CanTry(v0) && GUILayout.Button("Auto Fix"))
                {
                    if (StairAutoFix.TryFix(data, s, out var route))
                    {
                        BuildingEditorUtil.Mutate(b, "Fix Stair", from, () =>
                        {
                            var st = data.FindStair(sid);
                            if (st == null) return;
                            st.route.Clear();
                            st.route.AddRange(route);
                        });
                        autoFixFailedStairId = null;
                        StairSelection.Validate();
                    }
                    else autoFixFailedStairId = sid;
                }
                if (autoFixFailedStairId == sid)
                    EditorGUILayout.HelpBox("No automatic fix found", MessageType.Info);
            }

            if (GUILayout.Button("Delete Stair"))
            {
                BuildingEditorUtil.Mutate(b, "Delete Stair", from, () => data.RemoveStair(sid));
                StairSelection.Clear();
                GUIUtility.ExitGUI();
            }
        }

        void StairFloat(Building b, int from, string sid, string label, string undoName, float value,
            System.Action<StairData, float> set, string tooltip)
        {
            EditorGUI.BeginChangeCheck();
            float v = EditorGUILayout.DelayedFloatField(new GUIContent(label, tooltip), value);
            if (!EditorGUI.EndChangeCheck() || float.IsNaN(v) || float.IsInfinity(v)) return; // NaN would pass ClampStair
            BuildingEditorUtil.Mutate(b, undoName, from, () =>
            {
                var st = b.data.FindStair(sid);
                if (st == null) return;
                set(st, v);
                BuildingData.ClampStair(st);
            });
            autoFixFailedStairId = null;
        }

        void StairToggle(Building b, int from, string sid, string label, string undoName, bool value,
            System.Action<StairData, bool> set, string tooltip = null)
        {
            EditorGUI.BeginChangeCheck();
            bool v = EditorGUILayout.Toggle(new GUIContent(label, tooltip), value);
            if (!EditorGUI.EndChangeCheck()) return;
            BuildingEditorUtil.Mutate(b, undoName, from, () =>
            {
                var st = b.data.FindStair(sid);
                if (st != null) set(st, v);
            });
            autoFixFailedStairId = null;
        }

        static void DrawDoor(SerializedProperty door)
        {
            EditorGUILayout.LabelField("Door", EditorStyles.miniBoldLabel);
            var kind = door.FindPropertyRelative("kind");
            EditorGUILayout.PropertyField(kind, new GUIContent("Door Type"));
            EditorGUILayout.PropertyField(door.FindPropertyRelative("hingeOnRight"),
                new GUIContent("Hinge on Right", "Seen from the wall's R face."));
            if (kind.enumValueIndex == (int)DoorKind.Swing)
            {
                EditorGUILayout.PropertyField(door.FindPropertyRelative("bothWays"), new GUIContent("Opens Both Ways"));
                EditorGUILayout.PropertyField(door.FindPropertyRelative("openAngle"), new GUIContent("Open Angle"));
            }
            EditorGUILayout.PropertyField(door.FindPropertyRelative("speed"),
                new GUIContent("Speed", "Full openings per second."));
            var activation = door.FindPropertyRelative("activation");
            EditorGUILayout.PropertyField(activation, new GUIContent("Activation"));
            if (activation.enumValueIndex == (int)DoorActivation.Interact)
                EditorGUILayout.PropertyField(door.FindPropertyRelative("key"), new GUIContent("Key"));
            if (activation.enumValueIndex != (int)DoorActivation.Script)
            {
                // Empty playerTag = any collider (other doors' leaves excepted).
                var tag = door.FindPropertyRelative("playerTag");
                bool any = string.IsNullOrEmpty(tag.stringValue);
                bool newAny = EditorGUILayout.Toggle(new GUIContent("Any Object",
                    "Any collider triggers the door, regardless of its tag."), any);
                if (newAny != any) tag.stringValue = newAny ? "" : "Player";
                if (!newAny)
                {
                    string t = EditorGUILayout.TagField("Player Tag", tag.stringValue);
                    if (t != tag.stringValue) tag.stringValue = t;
                }
            }
            EditorGUILayout.PropertyField(door.FindPropertyRelative("locked"), new GUIContent("Locked"));
            EditorGUILayout.PropertyField(door.FindPropertyRelative("leafPrefab"),
                new GUIContent("Leaf Prefab", "Empty: default leaf. Scaled to fit the opening."));
            EditorGUILayout.PropertyField(door.FindPropertyRelative("onOpened"), new GUIContent("On Opened"));
            EditorGUILayout.PropertyField(door.FindPropertyRelative("onClosed"), new GUIContent("On Closed"));
        }
    }
}
