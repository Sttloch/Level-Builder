using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SnapForge.Editor
{
    /// <summary>
    /// Switches library materials between the Built-in Standard shader and the URP/HDRP Lit shader of the active
    /// pipeline, carrying over base colour, main texture (with tiling) and normal map. Pipeline packages are not
    /// referenced: shaders are found by name.
    /// </summary>
    [InitializeOnLoad]
    public static class PipelineMaterialAdapter
    {
        public enum ShaderFamily { BuiltIn, Urp, Hdrp }

        /// <summary>Property names of a shader family.</summary>
        public struct PropertyNames
        {
            public string shader, color, mainTex, normal;
        }

        public static PropertyNames NamesFor(ShaderFamily f)
        {
            switch (f)
            {
                case ShaderFamily.Urp: return new PropertyNames { shader = "Universal Render Pipeline/Lit", color = "_BaseColor", mainTex = "_BaseMap", normal = "_BumpMap" };
                case ShaderFamily.Hdrp: return new PropertyNames { shader = "HDRP/Lit", color = "_BaseColor", mainTex = "_BaseColorMap", normal = "_NormalMap" };
                default: return new PropertyNames { shader = "Standard", color = "_Color", mainTex = "_MainTex", normal = "_BumpMap" };
            }
        }

        /// <summary>Family of a shader by name; null when it is none of the three Lit shaders.</summary>
        public static ShaderFamily? FamilyOf(string shaderName)
        {
            foreach (ShaderFamily f in System.Enum.GetValues(typeof(ShaderFamily)))
                if (NamesFor(f).shader == shaderName) return f;
            return null;
        }

        static ShaderFamily CurrentFamily()
        {
            switch (TextureMaterialFactory.DetectPipeline())
            {
                case TextureMaterialFactory.Pipeline.Urp: return ShaderFamily.Urp;
                case TextureMaterialFactory.Pipeline.Hdrp: return ShaderFamily.Hdrp;
                default: return ShaderFamily.BuiltIn;
            }
        }

        /// <summary>True for assets under Packages/ that cannot be edited (immutable package contents).</summary>
        public static bool IsReadOnlyPackageAsset(string assetPath)
        {
            return !string.IsNullOrEmpty(assetPath)
                && assetPath.StartsWith("Packages/", System.StringComparison.Ordinal)
                && !AssetDatabase.IsOpenForEdit(assetPath);
        }

        /// <summary>Adapts the library's materials to the active pipeline; returns how many changed (with Undo).</summary>
        public static int Adapt(MaterialLibrary lib)
        {
            if (lib == null) return 0;
            var target = CurrentFamily();
            var to = NamesFor(target);
            var shader = Shader.Find(to.shader);
            if (shader == null) return 0;
            int n = 0, skipped = 0;
            var seen = new HashSet<Material>();
            foreach (var e in lib.entries)
            {
                var m = e?.material;
                if (m == null || m.shader == null || !seen.Add(m)) continue;
                var fam = FamilyOf(m.shader.name);
                if (fam == null || fam.Value == target) continue;
                if (IsReadOnlyPackageAsset(AssetDatabase.GetAssetPath(m))) { skipped++; continue; }
                var from = NamesFor(fam.Value);
                Color? color = m.HasProperty(from.color) ? m.GetColor(from.color) : (Color?)null;
                Texture tex = m.HasProperty(from.mainTex) ? m.GetTexture(from.mainTex) : null;
                var scale = m.HasProperty(from.mainTex) ? m.GetTextureScale(from.mainTex) : Vector2.one;
                var offset = m.HasProperty(from.mainTex) ? m.GetTextureOffset(from.mainTex) : Vector2.zero;
                Texture nrm = m.HasProperty(from.normal) ? m.GetTexture(from.normal) : null;

                Undo.RecordObject(m, "Adaptar materiales");
                m.shader = shader;
                if (color.HasValue && m.HasProperty(to.color)) m.SetColor(to.color, color.Value);
                if (m.HasProperty(to.mainTex))
                {
                    m.SetTexture(to.mainTex, tex);
                    m.SetTextureScale(to.mainTex, scale);
                    m.SetTextureOffset(to.mainTex, offset);
                }
                if (nrm != null && m.HasProperty(to.normal))
                {
                    m.SetTexture(to.normal, nrm);
                    m.EnableKeyword("_NORMALMAP");
                    if (target == ShaderFamily.Hdrp) m.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
                }
                EditorUtility.SetDirty(m);
                n++;
            }
            if (skipped > 0)
                Debug.LogWarning($"Snap Forge: {skipped} material(es) de un paquete de solo lectura no se adaptaron; copia la biblioteca a Assets/.");
            return n;
        }

        [MenuItem("Tools/Snap Forge/Adaptar materiales al render pipeline")]
        static void AdaptFromMenu()
        {
            var libs = new HashSet<MaterialLibrary>();
            var sel = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Building>() : null;
            if (sel != null && sel.library != null) libs.Add(sel.library);
            else
                foreach (var b in Resources.FindObjectsOfTypeAll<Building>())
                    if (b != null && b.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(b) && b.library != null)
                        libs.Add(b.library);
            int n = 0;
            foreach (var l in libs) n += Adapt(l);
            AssetDatabase.SaveAssets();
            Debug.Log($"Snap Forge: {n} material(es) adaptado(s) al render pipeline.");
        }

        static PipelineMaterialAdapter()
        {
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (!scene.isLoaded) return;
            var libs = new HashSet<MaterialLibrary>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var b in root.GetComponentsInChildren<Building>(true))
                    if (b.library != null && b.library.adaptToPipeline) libs.Add(b.library);
            int n = 0;
            foreach (var l in libs) n += Adapt(l);
            if (n == 0) return;
            AssetDatabase.SaveAssets();
            Debug.Log($"Snap Forge: {n} material(es) de la escena \"{scene.name}\" adaptado(s) al render pipeline.");
        }
    }
}
