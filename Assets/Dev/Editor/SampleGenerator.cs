using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LevelBuilder.Editor;

// Dev project only (not in the package): regenerates Samples~/EdificioDeEjemplo. The build happens in
// Assets/__SampleBuild (the player script is copied there first so it compiles), then the folder is copied with its
// .meta files (stable GUIDs) into the package and deleted. Player/ in Samples~ is the source of truth.
// Batchmode: launch once with -executeMethod Dev.SampleGenerator.Prepare, then with Dev.SampleGenerator.Regenerate
// (the player script must compile in between).
namespace Dev
{
    public static class SampleGenerator
    {
        const string Temp = "Assets/__SampleBuild";
        const string Target = "Packages/com.levelbuilder.core/Samples~/EdificioDeEjemplo";
        const string PlayerType = "LevelBuilder.Samples.SamplePlayer, LevelBuilder.Samples";

        [MenuItem("Tools/Level Builder/Dev/Regenerar muestra")]
        public static void Regenerate()
        {
            var playerType = Type.GetType(PlayerType);
            if (playerType == null)
            {
                Prepare();
                Debug.LogWarning("SampleGenerator: script del jugador copiado; vuelve a ejecutar tras compilar.");
                return;
            }

            var lib = DefaultLibrary.CreateOrGet(Temp);
            lib.saveFolder = "Assets/LevelBuilder/Materiales"; // the temp folder does not exist once imported
            lib.adaptToPipeline = true; // Standard materials switch to URP/HDRP Lit when the scene opens
            EditorUtility.SetDirty(lib);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Terreno";
            ground.transform.position = new Vector3(5f, -0.02f, 4f);
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            var dark = lib.entries.Find(e => e.name == "Gris oscuro")?.material;
            if (dark != null) ground.GetComponent<MeshRenderer>().sharedMaterial = dark;

            SampleBuilder.Build(null, lib);

            var player = new GameObject("Player") { tag = "Player" };
            player.transform.SetPositionAndRotation(new Vector3(2.5f, 1.1f, -3f), Quaternion.identity);
            player.AddComponent<CharacterController>();
            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.AddComponent<Camera>().nearClipPlane = 0.05f;
            cam.AddComponent<AudioListener>();
            cam.transform.SetParent(player.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            var so = new SerializedObject(player.AddComponent(playerType));
            so.FindProperty("cameraPivot").objectReferenceValue = cam.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, Temp + "/EdificioDeEjemplo.unity");
            AssetDatabase.SaveAssets();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Directory.CreateDirectory(Target);
            var oldGuids = ReadGuids(Target); // relative path -> guid of the previous generation
            foreach (var e in Directory.GetFileSystemEntries(Target))
            {
                var n = Path.GetFileName(e);
                if (n == "Player" || n == "Player.meta") continue;
                if (Directory.Exists(e)) Directory.Delete(e, true); else File.Delete(e);
            }
            CopyDir(Temp, Target); // Player comes back with the .meta files Unity gave it (stable from then on)
            KeepGuids(oldGuids);
            AssetDatabase.DeleteAsset(Temp);
            AssetDatabase.Refresh();
            Debug.Log("SampleGenerator: muestra regenerada en " + Target);
        }

        /// <summary>Copies the sample player (with its .meta files) into the temp folder so it compiles.</summary>
        public static void Prepare()
        {
            Directory.CreateDirectory(Temp);
            CopyDir(Target + "/Player", Temp + "/Player");
            if (File.Exists(Target + "/Player.meta")) File.Copy(Target + "/Player.meta", Temp + "/Player.meta", true);
            AssetDatabase.Refresh();
        }

        static Dictionary<string, string> ReadGuids(string root)
        {
            var map = new Dictionary<string, string>();
            foreach (var meta in Directory.GetFiles(root, "*.meta", SearchOption.AllDirectories))
            {
                var line = File.ReadAllLines(meta).FirstOrDefault(l => l.StartsWith("guid: "));
                if (line != null) map[meta.Substring(root.Length).Replace(Path.DirectorySeparatorChar, '/')] = line.Substring(6).Trim();
            }
            return map;
        }

        /// <summary>Regenerated assets get new GUIDs: put back the previous ones (metas and references in text
        /// assets) so the committed sample only changes where its content does.</summary>
        static void KeepGuids(Dictionary<string, string> oldGuids)
        {
            var swap = new Dictionary<string, string>();
            foreach (var kv in ReadGuids(Target))
                if (oldGuids.TryGetValue(kv.Key, out var old) && old != kv.Value) swap[kv.Value] = old;
            if (swap.Count == 0) return;
            foreach (var f in Directory.GetFiles(Target, "*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(f);
                if (ext != ".meta" && ext != ".unity" && ext != ".asset" && ext != ".mat") continue;
                var text = File.ReadAllText(f);
                var t2 = text;
                foreach (var kv in swap) t2 = t2.Replace(kv.Key, kv.Value);
                if (t2 != text) File.WriteAllText(f, t2);
            }
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from))
            {
                File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            }
            foreach (var d in Directory.GetDirectories(from))
                CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
        }
    }
}
