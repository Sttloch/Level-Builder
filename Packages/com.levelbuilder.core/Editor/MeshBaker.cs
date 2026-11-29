using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LevelBuilder.Editor
{
    /// <summary>
    /// Bakes the generated floors into saved objects whose meshes (and generated glass) are assets, so the building
    /// works in prefabs and builds without regenerating. A baked building is not edited until it is unbaked.
    /// </summary>
    public static class MeshBaker
    {
        public const string BakedMessage = "Edificio horneado: deshornea para editar";

        public static string DefaultFolder(Building b) => "Assets/LevelBuilder/Horneado/" + SafeName(b != null ? b.name : "Edificio");

        public static string BakedName(int floorIndex) => "Planta " + floorIndex + " (horneada)";

        /// <summary>Bakes every generated floor (converted floors are already saved and are skipped). No dialog; Undo.</summary>
        public static void Bake(Building b, string folder = null)
        {
            if (b == null || b.data == null || b.baked) return;
            var r = b.GetComponent<BuildingRenderer>();
            if (r == null) return;
            if (string.IsNullOrEmpty(folder)) folder = DefaultFolder(b);
            folder = folder.Replace('\\', '/').TrimEnd('/');
            EnsureFolder(folder);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var savedMats = new Dictionary<Material, Material>();
            for (int i = 0; i < b.data.floors.Count; i++)
            {
                if (b.IsConverted(i)) continue;
                int fi = i;
                var root = GeneratedCopy.CopyFloor(b, i, b.transform, (go, mesh) =>
                {
                    var path = AssetDatabase.GenerateUniqueAssetPath(folder + "/Planta" + fi + "_" + SafeName(go.name) + ".asset");
                    AssetDatabase.CreateAsset(mesh, path);
                    return mesh;
                });
                if (root == null)
                {
                    Debug.LogWarning("LevelBuilder: no se pudo hornear la planta " + i + " (" + b.data.floors[i].id + ")", b);
                    continue;
                }
                root.name = BakedName(i);
                root.AddComponent<BakedFloorMarker>().floorId = b.data.floors[i].id;
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = mr.sharedMaterials;
                    bool changed = false;
                    for (int k = 0; k < mats.Length; k++)
                    {
                        var m = mats[k];
                        if (m == null || EditorUtility.IsPersistent(m)) continue;
                        mats[k] = SaveMaterial(m, folder, savedMats); // generated at runtime (glass, fallback)
                        changed = true;
                    }
                    if (changed) mr.sharedMaterials = mats;
                }
                Undo.RegisterCreatedObjectUndo(root, "Hornear edificio");
            }
            AssetDatabase.SaveAssets();
            BuildingEditorUtil.Mutate(b, "Hornear edificio", -1, () => { b.baked = true; b.bakedFolder = folder; });
            r.Regenerate(); // removes the generated floors
            Undo.CollapseUndoOperations(group);
        }

        /// <summary>Deletes the baked copies (Undo) and, if asked, their assets (not undoable); regenerates. No dialog.</summary>
        public static void Unbake(Building b, bool deleteAssets)
        {
            if (b == null || b.data == null) return;
            if (BakedInPrefabAsset(b)) { Debug.LogWarning("LevelBuilder: " + PrefabMessage, b); return; }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var assets = new HashSet<string>();
            foreach (var m in b.GetComponentsInChildren<BakedFloorMarker>(true))
            {
                if (m == null) continue;
                if (deleteAssets) CollectAssets(m.gameObject, b.bakedFolder, assets);
                Undo.DestroyObjectImmediate(m.gameObject);
            }
            if (deleteAssets && assets.Count > 0)
            {
                foreach (var p in assets) AssetDatabase.DeleteAsset(p);
                var folder = b.bakedFolder;
                if (!string.IsNullOrEmpty(folder) && AssetDatabase.IsValidFolder(folder)
                    && Directory.GetFileSystemEntries(folder).Length == 0)
                    AssetDatabase.DeleteAsset(folder);
            }
            BuildingEditorUtil.Mutate(b, "Deshornear edificio", -1, () => b.baked = false);
            var r = b.GetComponent<BuildingRenderer>();
            if (r != null) r.Regenerate();
            Undo.CollapseUndoOperations(group);
        }

        /// <summary>Menu/inspector path: confirmation, then bake.</summary>
        public static void ConfirmAndBake(Building b)
        {
            if (b == null) return;
            if (EditorUtility.DisplayDialog("Hornear edificio",
                    "Las mallas se guardarán como assets en " + DefaultFolder(b) +
                    " y el edificio dejará de generarse desde los datos: no se podrá editar hasta deshornearlo. Se puede deshacer (los assets creados quedan en disco). ¿Continuar?",
                    "Hornear", "Cancelar"))
                Bake(b);
        }

        public const string PrefabMessage = "Deshornea dentro del prefab (abre el prefab)";

        /// <summary>Baked UI for the inspector and overlay: message and the "Deshornear" button only.</summary>
        public static void DrawBakedControls(Building b)
        {
            EditorGUILayout.HelpBox(BakedMessage + (string.IsNullOrEmpty(b.bakedFolder) ? "" : " (" + b.bakedFolder + ")"), MessageType.Info);
            if (BakedInPrefabAsset(b)) { EditorGUILayout.HelpBox(PrefabMessage, MessageType.Warning); return; }
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                if (GUILayout.Button("Deshornear")) ConfirmAndUnbake(b);
        }

        /// <summary>True if a baked root comes from a prefab asset (cannot be deleted from the instance).</summary>
        public static bool BakedInPrefabAsset(Building b)
        {
            if (b == null) return false;
            foreach (var m in b.GetComponentsInChildren<BakedFloorMarker>(true))
                if (m != null && PrefabUtility.IsPartOfPrefabInstance(m.gameObject) && !PrefabUtility.IsAddedGameObjectOverride(m.gameObject))
                    return true;
            return false;
        }

        /// <summary>Menu/inspector path: confirmation (delete assets or keep them), then unbake.</summary>
        public static void ConfirmAndUnbake(Building b)
        {
            if (b == null) return;
            if (BakedInPrefabAsset(b)) { EditorUtility.DisplayDialog("Deshornear edificio", PrefabMessage, "Aceptar"); return; }
            int choice = EditorUtility.DisplayDialogComplex("Deshornear edificio",
                "Se borrarán las copias horneadas y el edificio volverá a generarse desde los datos. ¿Borrar también los assets horneados de " +
                b.bakedFolder + "? Borrar los assets no se puede deshacer.",
                "Deshornear y borrar assets", "Cancelar", "Deshornear y conservar assets");
            if (choice == 0) Unbake(b, true);
            else if (choice == 2) Unbake(b, false);
        }

        // Only assets in the bake folder that the baked objects reference (never other user files there).
        static void CollectAssets(GameObject root, string folder, HashSet<string> into)
        {
            if (string.IsNullOrEmpty(folder)) return;
            var objs = new List<Object>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) objs.Add(mf.sharedMesh);
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true)) objs.Add(mc.sharedMesh);
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true)) objs.AddRange(mr.sharedMaterials);
            foreach (var o in objs)
            {
                if (o == null || !EditorUtility.IsPersistent(o)) continue;
                var p = AssetDatabase.GetAssetPath(o);
                if (p.StartsWith(folder + "/", System.StringComparison.Ordinal)) into.Add(p);
            }
        }

        static Material SaveMaterial(Material m, string folder, Dictionary<Material, Material> saved)
        {
            if (saved.TryGetValue(m, out var done)) return done;
            var copy = new Material(m) { name = m.name, hideFlags = HideFlags.None };
            var baseName = m.name.StartsWith("LevelBuilder Glass", System.StringComparison.Ordinal) ? "Vidrio" : SafeName(m.name);
            AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + baseName + ".mat"));
            saved[m] = copy;
            return copy;
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            int slash = folder.LastIndexOf('/');
            var parent = folder.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }

        static string SafeName(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim();
        }
    }
}
