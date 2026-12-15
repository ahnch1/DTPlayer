using System.IO;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace DTPlayer.App.EditorTools
{
    /// <summary>
    /// 재질 틀 만들기: Resources/Materials/DT_Lit_Opaque · DT_Lit_Transparent · DT_Lit_Emissive · DT_Unlit_Opaque · DT_Unlit_Transparent.
    /// 앱은 이 틀을 복사해 색만 바꿈. 에셋이 있어야 빌드에서 반투명 · 발광 셰이더 변형이 지워지지 않는다.
    /// 메뉴 DTPlayer › Setup › Create Materials, 또는 -executeMethod DTPlayer.App.EditorTools.MaterialSetup.CreateAll
    /// </summary>
    public static class MaterialSetup
    {
        const string Folder = "Assets/DTPlayer/Resources/Materials";

        [MenuItem("DTPlayer/Setup/Create Materials")]
        public static void CreateAll()
        {
            Directory.CreateDirectory(Folder);
            Save(Lit(false, false), "DT_Lit_Opaque");
            Save(Lit(true, false), "DT_Lit_Transparent");
            Save(Lit(false, true), "DT_Lit_Emissive");
            Save(Unlit(false), "DT_Unlit_Opaque");
            Save(Unlit(true), "DT_Unlit_Transparent");
            AssetDatabase.SaveAssets();
            Debug.Log("SETUP materials created");
        }

        static Material Lit(bool transparent, bool emissive)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0.12f);
            m.SetFloat("_Smoothness", 0.35f);
            m.SetFloat("_Cull", 0f);            // HTML 트윈은 거의 양면
            if (transparent) MakeTransparent(m);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            BaseShaderGUI.SetupMaterialBlendMode(m);
            return m;
        }

        static Material Unlit(bool transparent)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cull", 0f);
            if (transparent) MakeTransparent(m);
            BaseShaderGUI.SetupMaterialBlendMode(m);
            return m;
        }

        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);     // Transparent
            m.SetFloat("_Blend", 0f);       // Alpha
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.5f));
        }

        static void Save(Material m, string name)
        {
            var path = $"{Folder}/{name}.mat";
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old != null) { EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old); }
            else AssetDatabase.CreateAsset(m, path);
        }
    }
}
