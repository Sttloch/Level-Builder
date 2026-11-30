using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SnapForge;
using SnapForge.Editor;

namespace Dev
{
    /// <summary>Dev-only: opens a scene with the sample building for editor screenshots (-executeMethod Dev.ShotScene.Setup).</summary>
    public static class ShotScene
    {
        public static void Setup()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var lib = DefaultLibrary.CreateOrGet("Assets/SnapForge");
            var b = SampleBuilder.Build(null, lib);
            b.GetComponent<BuildingRenderer>().Regenerate();
            EditorSceneManager.SaveScene(scene, "Assets/Dev/Capturas.unity");
            Selection.activeGameObject = b.gameObject;
        }
    }
}
