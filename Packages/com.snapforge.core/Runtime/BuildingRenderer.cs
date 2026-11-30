using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using SnapForge.Geometry;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SnapForge
{
    /// <summary>Generates non-saved meshes from the Building data.</summary>
    [ExecuteAlways, RequireComponent(typeof(Building))]
    public class BuildingRenderer : MonoBehaviour
    {
        // Hidden in the hierarchy: generated objects are not user content (scene clicks select the Building).
        const HideFlags GenFlags = HideFlags.DontSave | HideFlags.NotEditable | HideFlags.HideInHierarchy;
        const string FallbackName = "Snap Forge Default";
        static Material fallbackMaterial;

        public Material defaultMaterial;
        /// <summary>
        /// Window glass. Null: a transparent clone of the default material, created at runtime and cached.
        /// For player builds (and for HDRP) assign a transparent material asset here: the runtime-generated glass
        /// relies on transparent shader variants that may be stripped from builds when no material asset uses them,
        /// in which case it renders opaque.
        /// </summary>
        public Material glassMaterial;

        const string GlassPrefix = "Snap Forge Glass ";
        Material generatedGlass;

        Building building;
        bool pending;
        readonly List<int> tmp = new List<int>();
        readonly SortedSet<int> toBuild = new SortedSet<int>();

        Building B => building != null ? building : (building = GetComponent<Building>());

        Dictionary<string, StairValidation> stairValidations = new Dictionary<string, StairValidation>();

        /// <summary>
        /// Validation of every stair in the data, keyed by stair id, as computed by the last regeneration (full or
        /// partial). The editor reads it to paint invalid stairs without recomputing.
        /// </summary>
        public IReadOnlyDictionary<string, StairValidation> StairValidations => stairValidations;

#if UNITY_EDITOR
        /// <summary>
        /// Editor only: a persistent material asset to serialize into defaultMaterial at creation, so player builds
        /// never depend on RenderPipelineAsset.defaultMaterial (editor-only) or Shader.Find (may be stripped).
        /// </summary>
        public static Material EditorDefaultMaterial()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null) return rp.defaultMaterial;
            return AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        }

        void Reset()
        {
            defaultMaterial = EditorDefaultMaterial();
            if (isActiveAndEnabled) B.MarkDirty(); // re-skin already generated parts (deferred)
        }

        // Material fields edited in the inspector: re-skin (deferred; OnValidate cannot rebuild objects).
        void OnValidate()
        {
            if (isActiveAndEnabled && B != null) B.MarkDirty();
        }
#endif

        /// <summary>
        /// The generated <see cref="Door"/> of a valid door opening, or null (unknown id, not a door, invalid opening,
        /// not generated yet). Generated doors are rebuilt whenever the building regenerates: look the door up again
        /// instead of caching it (the id is shown in the Building inspector, "Copiar id").
        /// </summary>
        public Door FindDoor(string openingId)
        {
            if (string.IsNullOrEmpty(openingId)) return null;
            for (int c = 0; c < transform.childCount; c++)
            {
                var floor = transform.GetChild(c);
                if (!IsGeneratedFloor(floor, out _)) continue;
                var doors = floor.Find("Doors");
                var t = doors != null ? doors.Find(openingId) : null;
                var door = t != null ? t.GetComponent<Door>() : null;
                if (door != null) return door;
            }
            // Saved copies (converted floors): a Door with a relay for this opening.
            foreach (var relay in GetComponentsInChildren<DoorEventRelay>(true))
                if (relay.openingId == openingId && relay.building == B && !IsUnderGeneratedFloor(relay.transform))
                {
                    var door = relay.GetComponent<Door>();
                    if (door != null) return door;
                }
            return null;
        }

        bool IsUnderGeneratedFloor(Transform t)
        {
            for (; t != null && t != transform; t = t.parent)
                if (t.parent == transform && IsGeneratedFloor(t, out _)) return true;
            return false;
        }

        // Last resort when no material was serialized (e.g. component added from code in a player).
        static Material DefaultMaterial()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null) return rp.defaultMaterial;
            if (fallbackMaterial != null) return fallbackMaterial;
            // Reuse one that survived a domain reload (DontSave objects are never unloaded).
            foreach (var existing in Resources.FindObjectsOfTypeAll<Material>())
                if (existing != null && existing.name == FallbackName) return fallbackMaterial = existing;
            var sh = Shader.Find("Standard");
            if (sh == null) return null;
            fallbackMaterial = new Material(sh) { name = FallbackName, hideFlags = HideFlags.DontSave };
            return fallbackMaterial;
        }

        /// <summary>Only DontSave children named "Floor {n}" are generated floors; user children are never touched.</summary>
        public static bool IsGeneratedFloor(Transform t, out int index)
        {
            index = -1;
            return (t.gameObject.hideFlags & HideFlags.DontSave) == HideFlags.DontSave
                && t.name.StartsWith("Floor ", System.StringComparison.Ordinal)
                && int.TryParse(t.name.Substring(6), out index);
        }

        void OnEnable()
        {
            B.Changed += OnChanged;
            B.ConsumeDirty(tmp); // pending state is covered by the full regenerate below
#if UNITY_EDITOR
            // OnEnable can run while the hierarchy is being activated (SetActive, Undo re-activation, domain
            // reload): destroying the existing generated children then is an error. Keep them and regenerate
            // on the next editor update instead.
            if (HasGeneratedChildren()) { B.MarkDirty(); return; }
#endif
            Regenerate();
        }

        bool HasGeneratedChildren()
        {
            for (int c = 0; c < transform.childCount; c++)
                if (IsGeneratedFloor(transform.GetChild(c), out _)) return true;
            return false;
        }

        void OnDisable()
        {
            if (building != null) building.Changed -= OnChanged;
#if UNITY_EDITOR
            EditorApplication.update -= EditorFlush;
#endif
            pending = false;
        }

        void OnDestroy()
        {
            for (int c = transform.childCount - 1; c >= 0; c--)
            {
                var t = transform.GetChild(c);
                if (IsGeneratedFloor(t, out _)) DestroyFloorObject(t.gameObject);
            }
            if (generatedGlass == null) generatedGlass = FindGeneratedGlass(null);
            if (generatedGlass != null) { DestroyObj(generatedGlass); generatedGlass = null; }
        }

        void OnChanged()
        {
#if UNITY_EDITOR
            // Always defer in the editor (also in play mode): OnValidate cannot create/destroy
            // GameObjects, and this batches same-frame changes. EditorApplication.update ticks in play mode.
            if (!pending) { pending = true; EditorApplication.update += EditorFlush; }
#else
            Flush();
#endif
        }

#if UNITY_EDITOR
        void EditorFlush()
        {
            EditorApplication.update -= EditorFlush;
            if (this == null) return;
            Flush();
        }
#endif

        void Flush()
        {
            pending = false;
            if (this == null || B == null) return;
            bool all = B.ConsumeDirty(tmp);
            if (all) { Regenerate(-1); return; }
            toBuild.Clear();
            foreach (var i in tmp) AddWithNeighbours(i);
            BuildSet();
        }

        void AddWithNeighbours(int i)
        {
            for (int k = i - 1; k <= i + 1; k++) toBuild.Add(k);
        }

        /// <summary>Rebuilds a floor (and its neighbours, whose ceiling/slab depend on it). -1 = all floors.</summary>
        public void Regenerate(int floorIndex = -1)
        {
            if (B.data == null) return;
            toBuild.Clear();
            if (floorIndex < 0)
            {
                RemoveGenerated(-1);
                for (int i = 0; i < B.data.floors.Count; i++) toBuild.Add(i);
            }
            else AddWithNeighbours(floorIndex);
            BuildSet();
        }

        // Materials/library the generated floors were built with: a change re-skins every floor (also the glass,
        // whose clone of the old default would otherwise be destroyed under floors not being rebuilt).
        Material builtDefault;
        MaterialLibrary builtLibrary;
        bool builtOnce;

        void BuildSet()
        {
            int n = B.data.floors.Count;
            if (builtOnce && (!ReferenceEquals(builtDefault, defaultMaterial) || !ReferenceEquals(builtLibrary, B.library)))
                for (int i = 0; i < n; i++) toBuild.Add(i);
            builtDefault = defaultMaterial;
            builtLibrary = B.library;
            builtOnce = true;
            ValidateStairs();
            // Baked: the saved copies are the building now; leftover generated floors go away, nothing is built.
            if (B.baked) { RemoveGenerated(-1); toBuild.Clear(); return; }
            RemoveGenerated(n);
            // Converted floors are user content now: their generated object goes away and is not rebuilt.
            for (int i = 0; i < n; i++)
                if (B.IsConverted(i)) RemoveGeneratedFloor(i);
            foreach (var i in toBuild)
                if (i >= 0 && i < n && !B.IsConverted(i)) BuildFloorObject(i);
            toBuild.Clear();
        }

        // Once per pass: every stair in the data is validated once and the result is shared by the stair objects,
        // the slab holes of floors N and N+1 and StairValidations (deleted stairs drop out).
        void ValidateStairs()
        {
            var next = new Dictionary<string, StairValidation>();
            foreach (var s in B.data.stairs)
                if (s != null && !string.IsNullOrEmpty(s.id) && !next.ContainsKey(s.id))
                    next[s.id] = StairValidator.Validate(B.data, s);
            stairValidations = next;
        }

        // Removes generated floors with index >= n (stale); n < 0 removes all generated floors.
        void RemoveGenerated(int n)
        {
            for (int c = transform.childCount - 1; c >= 0; c--)
            {
                var t = transform.GetChild(c);
                if (IsGeneratedFloor(t, out int idx) && (n < 0 || idx >= n))
                    DestroyFloorObject(t.gameObject);
            }
        }

        void RemoveGeneratedFloor(int i)
        {
            for (int c = transform.childCount - 1; c >= 0; c--)
            {
                var t = transform.GetChild(c);
                if (IsGeneratedFloor(t, out int idx) && idx == i) DestroyFloorObject(t.gameObject);
            }
        }

        void BuildFloorObject(int i)
        {
            RemoveGeneratedFloor(i);

            var f = B.data.floors[i];
            bool top = i == B.data.floors.Count - 1;

            var root = new GameObject("Floor " + i) { hideFlags = GenFlags };
            root.transform.SetParent(transform, false);
            var marker = root.AddComponent<GeneratedFloorMarker>();
            marker.ownerId = GeneratedFloorMarker.KeyOf(this);
            marker.hideFlags = GenFlags | HideFlags.HideInInspector;
            // Regions once per floor build: shared by the slabs and the region material lookups.
            var regions = PlanarFaces.Compute(f).regions;
            var below = i > 0 && B.data.floors[i - 1] != null ? PlanarFaces.Compute(B.data.floors[i - 1]).regions : null;
            System.Func<string, Material> mat = key => MaterialOf(f, key, regions);
            AddPart(root.transform, "Walls", WallMeshBuilder.Build(f, f.elevation, top ? null : B.data.floors[i + 1]), mat);
            AddPart(root.transform, "Floor", SlabMeshBuilder.BuildFloor(f, regions, StairHoles(f.id, false), below), mat);
            AddPart(root.transform, "Ceiling", SlabMeshBuilder.BuildCeiling(f, regions, top, StairHoles(f.id, true)), mat);
            BuildOpenings(root.transform, f);
            BuildStairs(root.transform, f, mat);
        }

        // ---- Stairs ----

        // fromSide: holes of the stairs leaving this floor (its ceiling); otherwise of those arriving (its floor slab).
        // Only stairs with a valid layout whose hole lies inside one region of the upper floor, crossing no wall and
        // no other stair's hole, cut the slabs.
        List<IList<Vector2>> StairHoles(string floorId, bool fromSide)
        {
            List<IList<Vector2>> holes = null;
            foreach (var s in B.data.stairs)
            {
                if (s == null || (fromSide ? s.fromFloorId : s.toFloorId) != floorId) continue;
                if (!TryGetStairValidation(s, out var v)) continue;
                var l = v.layout;
                if (l == null || !l.ok || l.hole == null || l.hole.Count < 3 ||
                    v.issues.Contains(StairIssue.HoleCrossesWall) || v.issues.Contains(StairIssue.HoleOutsideFloor)) continue;
                (holes ?? (holes = new List<IList<Vector2>>())).Add(l.hole);
            }
            return holes;
        }

        bool TryGetStairValidation(StairData s, out StairValidation v)
        {
            v = null;
            return s != null && !string.IsNullOrEmpty(s.id) && stairValidations.TryGetValue(s.id, out v) && v != null;
        }

        // Stairs leaving this floor; generated even when invalid (an invalid layout gives empty meshes).
        void BuildStairs(Transform root, FloorData f, System.Func<string, Material> mat)
        {
            Transform stairs = null;
            foreach (var s in B.data.stairs)
            {
                if (s == null || s.fromFloorId != f.id || !TryGetStairValidation(s, out var v)) continue;
                if (stairs == null) stairs = NewChild(root, "Stairs").transform;
                if (stairs.Find(s.id) != null) continue; // duplicate id: first one wins, like StairValidations
                var go = NewChild(stairs, s.id);
                var l = v.layout;
                float baseY = f.elevation;

                var steps = AddMappedMeshObject(go.transform, "Steps", StairMeshBuilder.Steps(s, l, baseY), mat, out var stepsMesh);
                if (!s.collisionRamp)
                {
                    var mc = steps.AddComponent<MeshCollider>();
                    if (stepsMesh.vertexCount > 0) mc.sharedMesh = stepsMesh;
                }
                if (s.collisionRamp)
                {
                    // Colliders only: no MeshFilter/MeshRenderer. The meshes are DontSave and found through the
                    // colliders when the floor is destroyed. The ramp is the walking surface; the steps' side faces
                    // keep a character beside the stair out of the solid block.
                    AddColliderMesh(NewChild(go.transform, "Ramp"), "Ramp", StairMeshBuilder.Ramp(l, baseY, id: s.id));
                    AddColliderMesh(NewChild(go.transform, "StepsSides"), "StepsSides", StairMeshBuilder.StepSides(s, l, baseY));
                }
                if (s.railLeft || s.railRight)
                {
                    // Visual rail (inset into the stair) without its own collider: thin boxes just outside the
                    // footprint block instead, so the whole width stays walkable.
                    var rails = AddMappedMeshObject(go.transform, "Rails", StairMeshBuilder.Rails(s, l, baseY), mat, out _);
                    AddColliderMesh(rails, "RailColliders", StairMeshBuilder.RailColliders(s, l, baseY));
                }
            }
        }

        static void AddColliderMesh(GameObject go, string meshName, MeshData md)
        {
            var mc = go.AddComponent<MeshCollider>();
            if (md.vertices.Count == 0) return;
            var mesh = md.ToMesh();
            mesh.hideFlags = GenFlags;
            mesh.name = meshName;
            mc.sharedMesh = mesh;
        }

        // A serialized Built-in "Default-Material" renders pink under a scriptable pipeline: use the pipeline's one.
        Material BaseMaterial =>
            defaultMaterial == null || (IsBuiltinDefault(defaultMaterial) && GraphicsSettings.currentRenderPipeline != null)
                ? DefaultMaterial() : defaultMaterial;

        // The name is read once per material instance, not per face.
        Material builtinCheckedFor;
        bool builtinCheckedResult;
        bool IsBuiltinDefault(Material m)
        {
            if (!ReferenceEquals(builtinCheckedFor, m))
            {
                builtinCheckedFor = m;
                builtinCheckedResult = m.name == BuiltinDefaultName && m.shader != null && m.shader.name == "Standard";
            }
            return builtinCheckedResult;
        }
        const string BuiltinDefaultName = "Default-Material";

        // Stored material of the face, or the default (missing/destroyed references count as unassigned).
        Material MaterialOf(FloorData f, string key, List<Region> regions)
        {
            var m = FaceMaterialRules.Get(B.data, f, key, regions);
            return m != null ? m : BaseMaterial;
        }

        Vector2 SizeOf(Material m) => B.library != null ? B.library.SizeOf(m) : Vector2.one;

        void AddPart(Transform parent, string name, MeshData md, System.Func<string, Material> mat)
        {
            var go = AddMappedMeshObject(parent, name, md, mat, out var mesh);
            var mc = go.AddComponent<MeshCollider>();
            if (mesh.vertexCount > 0) mc.sharedMesh = mesh;
        }

        // One submesh per material, UVs at real scale, plus the FaceKeyMap (triangle -> face key) for painting.
        GameObject AddMappedMeshObject(Transform parent, string name, MeshData md, System.Func<string, Material> mat, out Mesh mesh)
        {
            var go = NewChild(parent, name);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mesh = md.ToMesh(mat, SizeOf, out var materials, out var map);
            mesh.hideFlags = GenFlags;
            mesh.name = name;
            mf.sharedMesh = mesh;
            mr.sharedMaterials = materials.Length > 0 ? materials : new[] { BaseMaterial };
            var keys = go.AddComponent<FaceKeyMap>();
            keys.hideFlags = GenFlags | HideFlags.HideInInspector;
            foreach (var e in map)
                keys.entries.Add(new FaceKeyMap.Entry { key = e.key, submesh = e.submesh, firstTri = e.firstTri, triCount = e.triCount });
            return go;
        }

        static GameObject AddMeshObject(Transform parent, string name, MeshData md, Material material, out Mesh mesh)
        {
            var go = NewChild(parent, name);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mesh = md.ToMesh();
            mesh.hideFlags = GenFlags;
            mesh.name = name;
            mf.sharedMesh = mesh;
            mr.sharedMaterial = material;
            return go;
        }

        static GameObject NewChild(Transform parent, string name)
        {
            var go = new GameObject(name) { hideFlags = GenFlags };
            go.transform.SetParent(parent, false);
            return go;
        }

        // ---- Doors and windows (valid openings only) ----

        const float LeafGap = 0.01f;
        const float LeafThickness = 0.04f;
        const float FrameBar = 0.05f;

        void BuildOpenings(Transform root, FloorData f)
        {
            Transform doors = null, windows = null;
            foreach (var kv in OpeningLayout.Compute(f))
            {
                var s = f.GetSegment(kv.Key);
                var a = s != null ? f.GetNode(s.startNodeId) : null;
                var e = s != null ? f.GetNode(s.endNodeId) : null;
                if (a == null || e == null) continue;
                var d = e.position - a.position;
                if (d.sqrMagnitude < 1e-10f) continue;
                d.Normalize();
                // Forward = normal of the /R face, −LeftPerp(d); plan (x, y) -> local (x, elevation, y).
                var rot = Quaternion.LookRotation(new Vector3(d.y, 0f, -d.x), Vector3.up);
                foreach (var r in kv.Value)
                {
                    var o = r.opening;
                    if (!r.valid || o == null || string.IsNullOrEmpty(o.id)) continue;
                    if (o.type != OpeningType.Door && o.type != OpeningType.Window) continue;
                    var p = a.position + d * ((r.u0 + r.u1) * 0.5f);
                    var pos = new Vector3(p.x, f.elevation, p.y);
                    if (o.type == OpeningType.Door)
                    {
                        if (doors == null) doors = NewChild(root, "Doors").transform;
                        BuildDoor(doors, f, o, pos, rot);
                    }
                    else
                    {
                        if (windows == null) windows = NewChild(root, "Windows").transform;
                        BuildWindow(windows, o, pos, rot);
                    }
                }
            }
        }

        void BuildDoor(Transform parent, FloorData f, WallOpening o, Vector3 pos, Quaternion rot)
        {
            var go = NewChild(parent, o.id);
            go.SetActive(false); // configure fully before Door.Awake/OnEnable run (players, play mode)
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var settings = o.door != null ? o.door.Clone() : new DoorSettings();
            var size = new Vector3(o.width - 2f * LeafGap, o.height - LeafGap, LeafThickness);

            GameObject leaf;
            if (settings.leafPrefab != null)
            {
                leaf = NewChild(go.transform, "Leaf");
                var fit = InstantiateFitted(settings.leafPrefab, leaf.transform, size);
                if (OpeningBuilder.TryLocalBounds(fit.transform, out var fitted) && fitted.size.z > 1e-4f) size.z = fitted.size.z;
            }
            else
                leaf = AddMeshObject(go.transform, "Leaf", OpeningBuilder.DefaultLeaf(size.x, size.y, size.z), BaseMaterial, out _);

            var box = leaf.AddComponent<BoxCollider>();
            box.size = size;
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            // Kinematic body: moving the leaf's collider must not count as moving a static collider.
            var body = leaf.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var door = go.AddComponent<Door>();
            door.settings = settings;
            door.leaf = leaf.transform;
            door.leafSize = size;
            door.EnsureTrigger();
            // The relay looks the opening up by id when invoked: building.data may have been replaced (Undo).
            var relay = go.AddComponent<DoorEventRelay>();
            relay.building = B;
            relay.floorId = f.id;
            relay.openingId = o.id;
            go.SetActive(true);
        }

        void BuildWindow(Transform parent, WallOpening o, Vector3 pos, Quaternion rot)
        {
            var go = NewChild(parent, o.id);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            if (o.windowPrefab != null)
            {
                var fit = InstantiateFitted(o.windowPrefab, go.transform, new Vector3(o.width, o.height, 0f));
                fit.transform.localPosition += new Vector3(0f, o.sill, 0f);
                return;
            }
            var frame = AddMeshObject(go.transform, "Frame", OpeningBuilder.WindowFrame(o.width, o.height, FrameBar), BaseMaterial, out _);
            frame.transform.localPosition = new Vector3(0f, o.sill, 0f);
            float gw = Mathf.Max(0f, o.width - 2f * FrameBar), gh = Mathf.Max(0f, o.height - 2f * FrameBar);
            var glass = AddMeshObject(go.transform, "Glass", OpeningBuilder.Glass(gw, gh), GlassFor(), out _);
            glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            glass.transform.localPosition = new Vector3(0f, o.sill + FrameBar, 0f);
            var box = glass.AddComponent<BoxCollider>(); // the window blocks passage like the wall it sits in
            box.size = new Vector3(gw, gh, 0.02f);
            box.center = new Vector3(0f, gh * 0.5f, 0f);
        }

        // The prefab root keeps its own rotation/scale (e.g. FBX roots at (-90,0,0)), so the fit is applied to an
        // identity "Fit" pivot whose axes are the opening's. Returns the pivot.
        static GameObject InstantiateFitted(GameObject prefab, Transform parent, Vector3 size)
        {
            var pivot = NewChild(parent, "Fit");
            var inst = Instantiate(prefab, pivot.transform, false);
            inst.name = prefab.name;
            inst.transform.localPosition = Vector3.zero;
            SetGenFlags(inst);
            OpeningBuilder.FitToBox(pivot, size);
            return pivot;
        }

        static void SetGenFlags(GameObject g)
        {
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = GenFlags;
        }

        Material GlassFor()
        {
            if (glassMaterial != null) return glassMaterial;
            var basis = BaseMaterial;
            // The cached clone survives domain reloads as a DontSave object: find it by name instead of leaking one.
            if (generatedGlass == null) generatedGlass = FindGeneratedGlass(basis);
            if (generatedGlass != null && generatedGlass.name != GlassName(basis))
            {
                DestroyObj(generatedGlass); // base material changed
                generatedGlass = null;
            }
            if (generatedGlass == null)
            {
                generatedGlass = GlassMaterial.Create(basis);
                if (generatedGlass != null) generatedGlass.name = GlassName(basis);
            }
            return generatedGlass;
        }

        string GlassName(Material basis) =>
            GlassPrefix + GeneratedFloorMarker.KeyOf(this) + "/" + (basis != null ? GeneratedFloorMarker.KeyOf(basis) : 0UL);

        // basis == null: any glass this renderer created, whatever it was based on.
        Material FindGeneratedGlass(Material basis)
        {
            string exact = basis != null ? GlassName(basis) : null;
            string prefix = GlassPrefix + GeneratedFloorMarker.KeyOf(this) + "/";
            Material any = null;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || (m.hideFlags & HideFlags.DontSave) == 0 || !m.name.StartsWith(prefix, System.StringComparison.Ordinal)) continue;
                if (m.name == exact) return m;
                if (any == null) any = m;
            }
            return any;
        }

        // Only meshes this instance created are destroyed: inherited (e.g. Instantiate-copied) ones are shared,
        // and meshes without DontSave (a user prefab's assets) are never touched.
        void DestroyFloorObject(GameObject root)
        {
            var marker = root.GetComponent<GeneratedFloorMarker>();
            if (marker != null && marker.ownerId == GeneratedFloorMarker.KeyOf(this))
            {
                // Collider-only meshes (stair ramps) too; a mesh shared by filter and collider is destroyed once.
                var meshes = new HashSet<Mesh>();
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) meshes.Add(mf.sharedMesh);
                foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
                    if (mc.sharedMesh != null) meshes.Add(mc.sharedMesh);
                foreach (var m in meshes)
                    if ((m.hideFlags & HideFlags.DontSave) == HideFlags.DontSave)
                        DestroyObj(m);
            }
            // Object.Destroy is deferred to the end of the frame: rename so the dying floor is no longer a generated
            // floor (FindDoor, RemoveGenerated) in the meantime.
            if (Application.isPlaying) root.name = "Destroyed Floor";
            DestroyObj(root);
        }

        static void DestroyObj(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
