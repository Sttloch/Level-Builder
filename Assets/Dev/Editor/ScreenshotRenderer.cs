using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SnapForge;
using SnapForge.Editor;

namespace Dev
{
    /// <summary>Dev-only: renders the sample building from several cameras to PNGs (batchmode -executeMethod Dev.ScreenshotRenderer.Render).</summary>
    public static class ScreenshotRenderer
    {
        const string LibFolder = "Assets/__Shots";
        static int W = 1600, H = 900;

        public static void Render()
        {
            string outDir = System.Environment.GetEnvironmentVariable("SF_SHOTS_DIR");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath("TestResults/shots");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.8f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.6f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.3f);

            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            var lib = DefaultLibrary.CreateOrGet(LibFolder);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = new Vector3(5f, -0.01f, 3f);
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            var gm = new Material(Shader.Find("Standard")) { color = new Color(0.42f, 0.48f, 0.38f) };
            ground.GetComponent<Renderer>().sharedMaterial = gm;

            var b = SampleBuilder.Build(null, lib);
            var r = b.GetComponent<BuildingRenderer>();
            r.Regenerate();

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.74f, 0.86f);
            cam.fieldOfView = 50f;

            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SF_MARKETING")))
            {
                W = 2400; H = 1600;
                Shot(cam, outDir, "m_hero_a", new Vector3(15f, 8f, -12f), new Vector3(5f, 2.2f, 3.5f), 42f);
                Shot(cam, outDir, "m_hero_b", new Vector3(-7f, 9f, -9f), new Vector3(5f, 2f, 3.5f), 45f);
                Shot(cam, outDir, "m_hero_c", new Vector3(-12f, 11f, -15f), new Vector3(1.8f, 2.5f, 7f), 45f);
                W = 1600; H = 900;
            }

            Shot(cam, outDir, "01_exterior_sur", new Vector3(14f, 7f, -11f), new Vector3(4.5f, 2.5f, 3f));
            Shot(cam, outDir, "02_exterior_balcon", new Vector3(3f, 4.5f, -9f), new Vector3(7.5f, 3.5f, 0f));
            Shot(cam, outDir, "03_exterior_norte", new Vector3(-6f, 6f, 16f), new Vector3(5f, 2.5f, 4f));
            Shot(cam, outDir, "04_planta_superior", new Vector3(5f, 22f, 4f), new Vector3(5f, 0f, 4.01f), 45f);

            // Upper floor hidden: look inside the ground floor (stairs, interior door, windows).
            var floors = new System.Collections.Generic.List<GameObject>();
            foreach (Transform t in b.transform)
                if (BuildingRenderer.IsGeneratedFloor(t, out int idx) && idx >= 1) { t.gameObject.SetActive(false); floors.Add(t.gameObject); }
            Shot(cam, outDir, "05_interior_planta_baja", new Vector3(5f, 9f, -3f), new Vector3(4f, 0.8f, 4f));
            Shot(cam, outDir, "06_escalera", new Vector3(0.6f, 2.2f, 7.2f), new Vector3(2.5f, 1.2f, 2.5f), 60f);
            foreach (var g in floors) g.SetActive(true);

            Shot(cam, outDir, "07_interior_planta_alta", new Vector3(1.2f, 4.7f, 7.4f), new Vector3(6f, 3.6f, 1.5f), 65f);

            AssetDatabase.DeleteAsset(LibFolder);
            Debug.Log("[Shots] written to " + outDir);
        }

        static void Shot(Camera cam, string dir, string name, Vector3 pos, Vector3 look, float fov = 50f)
        {
            cam.fieldOfView = fov;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
