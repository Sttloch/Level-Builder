#if LEVELBUILDER_PROBUILDER
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;

namespace LevelBuilder.Editor
{
    /// <summary>
    /// Converts generated floors into saved, editable ProBuilder objects. A converted floor leaves parametric
    /// control: its id goes into <see cref="Building.convertedFloors"/> and the renderer stops generating it.
    /// </summary>
    [InitializeOnLoad]
    public static class ProBuilderConverter
    {
        static readonly HashSet<string> MeshParts = new HashSet<string> { "Walls", "Floor", "Ceiling", "Steps", "StepsSides", "Rails" };

        static ProBuilderConverter()
        {
            BuildingInspector.ConvertFloorHandler = ConfirmAndConvert;
        }

        /// <summary>Asks for confirmation, then converts the floor (Undo).</summary>
        public static void ConfirmAndConvert(Building b, int floorIndex)
        {
            if (EditorUtility.DisplayDialog("Convertir a ProBuilder",
                    "La planta dejará de generarse desde los datos: los cambios en paredes, aberturas o escaleras de esta planta ya no se verán. Se puede deshacer o usar \"Volver a generar\". ¿Continuar?",
                    "Convertir", "Cancelar"))
            {
                var go = ConvertFloor(b, floorIndex);
                if (go != null) Selection.activeGameObject = go;
            }
        }

        /// <summary>Converts one floor into "Planta N (ProBuilder)" (a normal saved child). No dialog; Undo.</summary>
        public static GameObject ConvertFloor(Building b, int floorIndex)
        {
            if (b == null || b.data == null || floorIndex < 0 || floorIndex >= b.data.floors.Count) return null;
            if (b.IsConverted(floorIndex)) return null;
            var r = b.GetComponent<BuildingRenderer>();
            if (r == null) return null;
            r.Regenerate(floorIndex); // up to date with the data (flushes pending changes)
            Transform gen = null;
            for (int c = 0; c < b.transform.childCount; c++)
                if (BuildingRenderer.IsGeneratedFloor(b.transform.GetChild(c), out int idx) && idx == floorIndex)
                    gen = b.transform.GetChild(c);
            if (gen == null) return null;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();

            var root = new GameObject(BuildingInspector.ConvertedName(floorIndex));
            root.transform.SetParent(b.transform, false);
            root.transform.localPosition = gen.localPosition;
            root.transform.localRotation = gen.localRotation;
            root.transform.localScale = gen.localScale;
            for (int c = 0; c < gen.childCount; c++) CopyTree(gen.GetChild(c), root.transform);
            Undo.RegisterCreatedObjectUndo(root, "Convertir a ProBuilder");

            var f = b.data.floors[floorIndex];
            BuildingEditorUtil.Mutate(b, "Convertir a ProBuilder", floorIndex, () => b.convertedFloors.Add(f.id));
            Undo.CollapseUndoOperations(group);
            return root;
        }

        /// <summary>Converts every floor not yet converted. Returns the last created object (or null).</summary>
        public static GameObject ConvertAll(Building b)
        {
            GameObject last = null;
            if (b == null || b.data == null) return null;
            for (int i = 0; i < b.data.floors.Count; i++)
            {
                var go = ConvertFloor(b, i);
                if (go != null) last = go;
            }
            return last;
        }

        // Copies a generated subtree as normal (saved) objects with their own mesh copies. Mesh parts
        // (walls, slabs, steps, rails) become ProBuilderMesh; doors, windows and collider-only ramps stay plain.
        static void CopyTree(Transform src, Transform parent)
        {
            var dst = new GameObject(src.name);
            dst.transform.SetParent(parent, false);
            dst.transform.localPosition = src.localPosition;
            dst.transform.localRotation = src.localRotation;
            dst.transform.localScale = src.localScale;
            dst.layer = src.gameObject.layer;
            dst.SetActive(src.gameObject.activeSelf);

            var mf = src.GetComponent<MeshFilter>();
            var mr = src.GetComponent<MeshRenderer>();
            bool pb = MeshParts.Contains(src.name) && mf != null && mr != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0;
            Mesh copied = null;
            if (mf != null && mf.sharedMesh != null)
            {
                copied = CopyMesh(mf.sharedMesh);
                dst.AddComponent<MeshFilter>().sharedMesh = copied;
            }
            if (mr != null) dst.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
            if (pb) copied = ToProBuilder(dst);

            foreach (var mc in src.GetComponents<MeshCollider>())
            {
                var c = dst.AddComponent<MeshCollider>();
                c.convex = mc.convex;
                c.isTrigger = mc.isTrigger;
                if (mc.sharedMesh == null) continue;
                c.sharedMesh = mf != null && mc.sharedMesh == mf.sharedMesh ? copied : CopyMesh(mc.sharedMesh);
            }
            foreach (var bc in src.GetComponents<BoxCollider>())
            {
                var c = dst.AddComponent<BoxCollider>();
                c.center = bc.center; c.size = bc.size; c.isTrigger = bc.isTrigger;
            }

            for (int i = 0; i < src.childCount; i++) CopyTree(src.GetChild(i), dst.transform);
        }

        static Mesh CopyMesh(Mesh m)
        {
            var copy = Object.Instantiate(m);
            copy.name = m.name;
            copy.hideFlags = HideFlags.None;
            return copy;
        }

        // Faces keep their submesh (material); returns the mesh ProBuilder now renders.
        static Mesh ToProBuilder(GameObject go)
        {
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            var materials = go.GetComponent<MeshRenderer>().sharedMaterials;
            var pbMesh = go.AddComponent<ProBuilderMesh>();
            var importer = new MeshImporter(mesh, materials, pbMesh);
            importer.Import(new MeshImportSettings { quads = false, smoothing = false });
            pbMesh.ToMesh();
            pbMesh.Refresh();
            return go.GetComponent<MeshFilter>().sharedMesh;
        }

        static Building SelectedBuilding() =>
            Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Building>() : null;

        [MenuItem("GameObject/Level Builder/Convertir planta activa a ProBuilder", false, 30)]
        static void ConvertActiveFromMenu()
        {
            var b = SelectedBuilding();
            if (b != null) ConfirmAndConvert(b, BuildingEditorUtil.ActiveFloorIndex(b));
        }

        [MenuItem("GameObject/Level Builder/Convertir planta activa a ProBuilder", true)]
        static bool ConvertActiveValidate()
        {
            var b = SelectedBuilding();
            return b != null && !b.IsConverted(BuildingEditorUtil.ActiveFloorIndex(b));
        }
    }
}
#endif
