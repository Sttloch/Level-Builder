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
            var root = GeneratedCopy.CopyFloor(b, floorIndex, b.transform, ToProBuilder);
            if (root == null) return null;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var f = b.data.floors[floorIndex];
            root.name = BuildingInspector.ConvertedName(floorIndex);
            root.AddComponent<ConvertedFloorMarker>().floorId = f.id;
            Undo.RegisterCreatedObjectUndo(root, "Convertir a ProBuilder");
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

        // GeneratedCopy hook: the rendered mesh of walls, slabs, steps and rails becomes a ProBuilderMesh (faces keep
        // their submesh/material). Collider-only meshes (rail colliders, ramps) and doors/windows stay plain copies.
        static Mesh ToProBuilder(GameObject go, Mesh mesh)
        {
            var mf = go.GetComponent<MeshFilter>();
            var mr = go.GetComponent<MeshRenderer>();
            if (!MeshParts.Contains(go.name) || mf == null || mr == null || mf.sharedMesh != mesh || mesh.vertexCount == 0)
                return mesh;
            var materials = mr.sharedMaterials;
            var pbMesh = go.AddComponent<ProBuilderMesh>();
            var importer = new MeshImporter(mesh, materials, pbMesh);
            importer.Import(new MeshImportSettings { quads = false, smoothing = false });
            pbMesh.ToMesh();
            pbMesh.Refresh();
            return mf.sharedMesh;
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
