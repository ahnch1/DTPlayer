#nullable enable
using System;
using System.Collections.Generic;
using DTPlayer.Core.Scene;
using UnityEngine;

namespace DTPlayer.App.Render
{
    /// <summary>
    /// DtMaterial → Unity 재질. Resources/Materials 의 틀(URP Lit · Unlit, 불투명 · 반투명 · 발광)을 복사해 색 · 금속성 · 매끄러움 · 양면 · 텍스처만 바꿈.
    /// 틀 에셋이 있어야 빌드에서 셰이더 변형(반투명 · 발광)이 지워지지 않음 (메뉴 DTPlayer › Setup › Create Materials).
    /// </summary>
    public sealed class MaterialFactory : IDisposable
    {
        public const string LitOpaque = "Materials/DT_Lit_Opaque", LitTransparent = "Materials/DT_Lit_Transparent", LitEmissive = "Materials/DT_Lit_Emissive";
        public const string UnlitOpaque = "Materials/DT_Unlit_Opaque", UnlitTransparent = "Materials/DT_Unlit_Transparent";

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap"),
            Metallic = Shader.PropertyToID("_Metallic"), Smoothness = Shader.PropertyToID("_Smoothness"), Cull = Shader.PropertyToID("_Cull"),
            EmissionColor = Shader.PropertyToID("_EmissionColor"), ZWrite = Shader.PropertyToID("_ZWrite");

        readonly DtScene scene;
        readonly Dictionary<string, Material> templates = new Dictionary<string, Material>();
        readonly Material?[] materials;
        readonly Texture2D?[] textures;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        public MaterialFactory(DtScene scene)
        {
            this.scene = scene;
            materials = new Material?[scene.Materials.Count];
            textures = new Texture2D?[scene.Textures.Count];
        }

        public Material Get(int index)
        {
            if (index < 0 || index >= materials.Length) return Template(LitOpaque);
            return materials[index] ??= Create(scene.Materials[index]);
        }

        Material Create(DtMaterial d)
        {
            // three.js 와 같게: transparent 가 꺼져 있으면 opacity 는 무시 (불투명)
            var transparent = d.Transparent && (d.Opacity < 0.999f || d.Texture >= 0);
            var emissive = d.Shading == DtShading.Lit && d.Emission != null && d.EmissionIntensity > 0f;
            var template = d.Shading == DtShading.Unlit
                ? (transparent ? UnlitTransparent : UnlitOpaque)
                : emissive ? LitEmissive : transparent ? LitTransparent : LitOpaque;
            var m = new Material(Template(template)) { name = $"{d.Origin} {d.Color}" };
            owned.Add(m);
            var c = ParseColor(d.Color);
            c.a = d.Opacity;
            m.SetColor(BaseColor, c);
            m.SetFloat(Cull, d.DoubleSided ? 0f : 2f);
            if (d.Shading == DtShading.Lit)
            {
                m.SetFloat(Metallic, Mathf.Clamp01(d.Metallic));
                m.SetFloat(Smoothness, Mathf.Clamp01(d.Smoothness));
            }
            if (emissive) m.SetColor(EmissionColor, ParseColor(d.Emission!) * d.EmissionIntensity);
            if (transparent && !d.DepthWrite) m.SetFloat(ZWrite, 0f);
            if (d.Texture >= 0 && d.Texture < textures.Length) m.SetTexture(BaseMap, Texture(d.Texture));
            return m;
        }

        Texture2D Texture(int i)
        {
            if (textures[i] is { } t) return t;
            var d = scene.Textures[i];
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = $"dt_tex_{i}", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.LoadImage(Convert.FromBase64String(d.Png));
            owned.Add(tex);
            return textures[i] = tex;
        }

        Material Template(string resource)
        {
            if (templates.TryGetValue(resource, out var m)) return m;
            m = Resources.Load<Material>(resource);
            if (m == null) throw new InvalidOperationException($"Resources/{resource} 없음 (메뉴 DTPlayer › Setup › Create Materials)");
            templates[resource] = m;
            return m;
        }

        public static Color ParseColor(string hex) =>
            ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : Color.magenta;

        public void Dispose()
        {
            foreach (var o in owned) if (o != null) UnityEngine.Object.Destroy(o);
            owned.Clear();
        }
    }
}
