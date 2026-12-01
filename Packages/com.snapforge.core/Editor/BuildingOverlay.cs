using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Overlays;
using UnityEngine;

namespace SnapForge.Editor
{
    /// <summary>Scene view panel shown while a Building is selected: active floor, add/remove floor, height, wall, opening and stair tools.</summary>
    [Overlay(typeof(SceneView), "snapforge-building", "Snap Forge")]
    public class BuildingOverlay : IMGUIOverlay, ITransientOverlay
    {
        public bool visible => Selected() != null;

        static Building Selected()
        {
            var go = Selection.activeGameObject;
            return go != null ? go.GetComponent<Building>() : null;
        }

        public override void OnGUI()
        {
            var b = Selected();
            if (b == null || b.data == null) return;
            if (b.baked) { MeshBaker.DrawBakedControls(b); return; } // no edits while baked
            var data = b.data;

            using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(200)))
            {
                int fi = BuildingEditorUtil.ActiveFloorIndex(b);
                if (fi >= 0)
                {
                    var names = new string[data.floors.Count];
                    for (int i = 0; i < names.Length; i++) names[i] = i + ": " + data.floors[i].name;
                    int sel = EditorGUILayout.Popup("Active Floor", fi, names);
                    if (sel != fi) SetActiveFloor(b, sel);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("+ Floor")) AddFloor(b);
                    using (new EditorGUI.DisabledScope(data.floors.Count <= 1))
                        if (GUILayout.Button("− Floor")) RemoveTopFloor(b);
                }

                fi = BuildingEditorUtil.ActiveFloorIndex(b);
                if (fi >= 0)
                {
                    EditorGUI.BeginChangeCheck();
                    float h = EditorGUILayout.DelayedFloatField("Floor Height", data.floors[fi].height);
                    if (EditorGUI.EndChangeCheck())
                        SetFloorHeight(b, fi, h);
                }

                bool active = ToolManager.activeToolType == typeof(WallTool);
                bool want = GUILayout.Toggle(active, "Draw Walls", "Button");
                if (want != active)
                {
                    if (want) ToolManager.SetActiveTool<WallTool>();
                    else ToolManager.RestorePreviousPersistentTool();
                }
                if (active)
                    EditorGUILayout.HelpBox(
                        "Click: add point. Double-click / Esc / Enter: finish. Backspace: remove last point.\n" +
                        "Click a node: select; click the selected node again: start a wall from it.\n" +
                        "Drag a node: move (on release it joins nodes / splits walls).\n" +
                        "Double-click a wall: split.\n" +
                        "Shift+click: select wall · Delete or 'Remove Wall': remove it (merges the rooms).\n" +
                        "Ctrl: no grid. Shift: 15° angles.", MessageType.None);

                DrawPaintRow();

                DrawOpeningRow();
                DrawStairRow(b);
            }
        }

        static void DrawPaintRow()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool active = ToolManager.activeToolType == typeof(PaintTool);
                bool want = GUILayout.Toggle(active, "Paint", "Button");
                if (want != active)
                {
                    if (want) ToolManager.SetActiveTool<PaintTool>();
                    else ToolManager.RestorePreviousPersistentTool();
                }
                if (GUILayout.Button("Palette")) PaletteWindow.Open();
            }
            EditorGUI.BeginChangeCheck();
            var m = (Material)EditorGUILayout.ObjectField("Active Material", PaletteState.Active, typeof(Material), false);
            if (EditorGUI.EndChangeCheck()) PaletteState.Active = m;
            if (ToolManager.activeToolType != typeof(PaintTool)) return;
            EditorGUILayout.HelpBox(PaletteState.Active == null ? "Pick a material in the Palette." :
                "Click: paint a face. Shift+click: the whole piece.\n" +
                "Alt+click: eyedropper (picks the material). Esc: exit.", MessageType.None);
        }

        static void DrawStairRow(Building b)
        {
            bool active = ToolManager.activeToolType == typeof(StairTool);
            bool want = GUILayout.Toggle(active, "Stair", "Button");
            if (want != active)
            {
                if (want) ToolManager.SetActiveTool<StairTool>();
                else ToolManager.RestorePreviousPersistentTool();
            }
            if (!active) return;
            int fi = BuildingEditorUtil.ActiveFloorIndex(b);
            if (fi < 0 || fi + 1 >= b.data.floors.Count)
                EditorGUILayout.HelpBox(StairIssueText.NoFloorAboveHelp, MessageType.Info);
            else
                EditorGUILayout.HelpBox(
                    "Click: point (corner). Shift+click: curve point. Backspace: remove last.\n" +
                    "Enter / double-click: finish. Esc: cancel. Ctrl: no grid.\n" +
                    "Click a stair: select. Drag a point: move. Yellow side point: width.\n" +
                    "Delete: remove the selected point or, with no point, delete the stair. Red: problem (reason in the label).",
                    MessageType.None);
        }

        static readonly (OpeningType type, string label)[] OpeningModes =
        {
            (OpeningType.Door, "Door"), (OpeningType.Window, "Window"), (OpeningType.Empty, "Empty")
        };

        static void DrawOpeningRow()
        {
            bool toolOn = ToolManager.activeToolType == typeof(OpeningTool);
            EditorGUILayout.LabelField("Add Opening", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (var (type, label) in OpeningModes)
                {
                    bool on = toolOn && OpeningTool.Type == type;
                    bool want = GUILayout.Toggle(on, label, "Button");
                    if (want == on) continue;
                    if (want) OpeningTool.Activate(type);
                    else ToolManager.RestorePreviousPersistentTool();
                }
            }
            if (!toolOn) return;

            var presets = OpeningPresets.For(OpeningTool.Type);
            var names = new string[presets.Count];
            for (int i = 0; i < names.Length; i++)
                names[i] = presets[i].name + " (" + presets[i].width.ToString("0.##") + " × " + presets[i].height.ToString("0.##") + ")";
            OpeningTool.PresetIndex = EditorGUILayout.Popup("Preset", OpeningTool.PresetIndex, names);
            EditorGUILayout.HelpBox(
                "Click a wall: place (snaps to 0.1 m, Ctrl: no snap). Click an opening: select.\n" +
                "Drag an opening: move along the wall or to another. Yellow points: width, height and sill.\n" +
                "Delete: delete opening. Esc: deselect. Red: does not fit (reason in the label).", MessageType.None);
        }

        // View state: no Undo entry (it would spam the Undo history). SetDirty so it is still serialized; prefab
        // instances need the explicit override record that Undo.RecordObject would otherwise have made.
        internal static void SetActiveFloor(Building b, int index)
        {
            b.activeFloor = Mathf.Clamp(index, 0, b.data.floors.Count - 1);
            EditorUtility.SetDirty(b);
            if (PrefabUtility.IsPartOfPrefabInstance(b)) PrefabUtility.RecordPrefabInstancePropertyModifications(b);
            WallSelection.Clear();
            OpeningSelection.Clear();
            StairSelection.Clear();
            SceneView.RepaintAll();
        }

        internal static void AddFloor(Building b)
        {
            if (b == null || b.baked) return;
            BuildingEditorUtil.Mutate(b, "Add Floor", b.data.floors.Count, () =>
            {
                b.data.AddFloor();
                b.activeFloor = b.data.floors.Count - 1;
            });
            WallSelection.Clear();
        }

        internal static void RemoveTopFloor(Building b)
        {
            if (b == null || b.baked) return;
            if (b.data.floors.Count <= 1) return;
            BuildingEditorUtil.Mutate(b, "Remove Floor", b.data.floors.Count - 2, () =>
            {
                b.data.RemoveTopFloor();
                b.PruneConvertedFloors();
                b.activeFloor = Mathf.Clamp(b.activeFloor, 0, b.data.floors.Count - 1);
            });
            WallSelection.Clear();
            OpeningSelection.Clear();
            StairSelection.Validate();
        }

        internal static void SetFloorHeight(Building b, int index, float height)
        {
            if (b == null || b.baked) return;
            height = Mathf.Max(0.5f, height);
            BuildingEditorUtil.Mutate(b, "Floor Height", -1, () => b.data.SetFloorHeight(index, height));
        }
    }
}
