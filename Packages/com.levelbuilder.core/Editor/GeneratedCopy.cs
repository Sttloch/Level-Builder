using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LevelBuilder.Editor
{
    /// <summary>
    /// Copies a generated floor into persistent (saved) objects: own mesh copies (hideFlags None), materials,
    /// mesh/box colliders, kinematic leaf bodies and working doors (<see cref="Door"/> + <see cref="DoorEventRelay"/>).
    /// Generated-only helpers (GeneratedFloorMarker, FaceKeyMap) are not copied.
    /// </summary>
    public static class GeneratedCopy
    {
        /// <summary>
        /// Copies the generated floor at floorIndex (regenerating it first) under parent as an object named like the
        /// generated root. meshHook(gameObject, mesh) is called for every copied mesh (rendered meshes after the
        /// MeshFilter/MeshRenderer exist, collider-only meshes after) and returns the mesh to use; when it returns a
        /// different mesh the intermediate copy is destroyed. Returns null if the floor cannot be generated.
        /// No Undo: callers register the created root.
        /// </summary>
        public static GameObject CopyFloor(Building b, int floorIndex, Transform parent, Func<GameObject, Mesh, Mesh> meshHook = null)
        {
            if (b == null || b.data == null || floorIndex < 0 || floorIndex >= b.data.floors.Count) return null;
            var r = b.GetComponent<BuildingRenderer>();
            if (r == null) return null;
            r.Regenerate(floorIndex); // up to date with the data (flushes pending changes)
            Transform gen = null;
            for (int c = 0; c < b.transform.childCount; c++)
                if (BuildingRenderer.IsGeneratedFloor(b.transform.GetChild(c), out int idx) && idx == floorIndex)
                    gen = b.transform.GetChild(c);
            if (gen == null) return null;

            var ctx = new Ctx { building = b, floor = b.data.floors[floorIndex], hook = meshHook };
            var root = CopyNode(gen, parent, ctx);
            foreach (var d in ctx.doors) FinishDoor(d.src, d.dst, ctx);
            return root;
        }

        class Ctx
        {
            public Building building;
            public FloorData floor;
            public Func<GameObject, Mesh, Mesh> hook;
            public readonly Dictionary<Mesh, Mesh> meshes = new Dictionary<Mesh, Mesh>();
            public readonly Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform>();
            public readonly List<(Transform src, GameObject dst)> doors = new List<(Transform, GameObject)>();
        }

        static GameObject CopyNode(Transform src, Transform parent, Ctx ctx)
        {
            var dst = new GameObject(src.name);
            if (parent != null) dst.transform.SetParent(parent, false);
            dst.transform.localPosition = src.localPosition;
            dst.transform.localRotation = src.localRotation;
            dst.transform.localScale = src.localScale;
            dst.layer = src.gameObject.layer;
            ctx.map[src] = dst.transform;

            var mf = src.GetComponent<MeshFilter>();
            var mr = src.GetComponent<MeshRenderer>();
            if (mf != null)
            {
                var dmf = dst.AddComponent<MeshFilter>();
                if (mr != null) CopyRenderer(mr, dst.AddComponent<MeshRenderer>());
                if (mf.sharedMesh != null) dmf.sharedMesh = MeshFor(dst, mf.sharedMesh, ctx);
            }
            else if (mr != null) CopyRenderer(mr, dst.AddComponent<MeshRenderer>());

            foreach (var mc in src.GetComponents<MeshCollider>())
            {
                var c = dst.AddComponent<MeshCollider>();
                c.convex = mc.convex;
                c.isTrigger = mc.isTrigger;
                c.sharedMaterial = mc.sharedMaterial;
                if (mc.sharedMesh != null) c.sharedMesh = MeshFor(dst, mc.sharedMesh, ctx);
            }
            foreach (var bc in src.GetComponents<BoxCollider>())
            {
                var c = dst.AddComponent<BoxCollider>();
                c.center = bc.center; c.size = bc.size; c.isTrigger = bc.isTrigger; c.sharedMaterial = bc.sharedMaterial;
            }
            var body = src.GetComponent<Rigidbody>();
            if (body != null)
            {
                var db = dst.AddComponent<Rigidbody>();
                db.isKinematic = body.isKinematic;
                db.useGravity = body.useGravity;
            }
            if (src.GetComponent<Door>() != null) ctx.doors.Add((src, dst));

            for (int i = 0; i < src.childCount; i++) CopyNode(src.GetChild(i), dst.transform, ctx);
            dst.SetActive(src.gameObject.activeSelf);
            return dst;
        }

        static void CopyRenderer(MeshRenderer s, MeshRenderer d)
        {
            d.sharedMaterials = s.sharedMaterials;
            d.shadowCastingMode = s.shadowCastingMode;
            d.receiveShadows = s.receiveShadows;
        }

        // One copy per source mesh (a mesh shared by filter and collider stays shared), passed through the hook.
        static Mesh MeshFor(GameObject dst, Mesh src, Ctx ctx)
        {
            if (ctx.meshes.TryGetValue(src, out var done)) return done;
            var copy = Object.Instantiate(src);
            copy.name = src.name;
            copy.hideFlags = HideFlags.None;
            var mf = dst.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == null && ctx.hook != null) mf.sharedMesh = copy; // hooks see it in place
            var result = ctx.hook != null ? ctx.hook(dst, copy) : copy;
            if (result != copy) Object.DestroyImmediate(copy);
            ctx.meshes[src] = result;
            return result;
        }

        static void FinishDoor(Transform src, GameObject dst, Ctx ctx)
        {
            var srcDoor = src.GetComponent<Door>();
            bool active = dst.activeSelf;
            dst.SetActive(false); // configure fully before Door.Awake/OnEnable
            var (_, o) = ctx.building.data.FindOpening(ctx.floor, src.name);
            var door = dst.AddComponent<Door>();
            door.settings = o != null && o.door != null ? o.door.Clone() : new DoorSettings();
            door.leaf = srcDoor.leaf != null && ctx.map.TryGetValue(srcDoor.leaf, out var leaf) ? leaf : null;
            door.leafSize = srcDoor.leafSize;
            door.EnsureTrigger();
            var relay = dst.AddComponent<DoorEventRelay>();
            relay.building = ctx.building;
            relay.floorId = ctx.floor.id;
            relay.openingId = src.name;
            dst.SetActive(active);
        }
    }
}
