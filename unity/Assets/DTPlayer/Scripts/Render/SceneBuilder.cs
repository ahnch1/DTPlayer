#nullable enable
using System;
using System.Collections.Generic;
using DTPlayer.Core.Scene;
using UnityEngine;

namespace DTPlayer.App.Render
{
    /// <summary>
    /// DtScene → GameObject 트리. 탭마다 뿌리 하나 (한 번에 한 탭만 켬). 광원 노드는 만들지 않음 (조명은 SceneLighting).
    /// 처음 보는 탭만 만들고(지연 생성), 형상 · 재질은 탭끼리 같이 씀.
    /// </summary>
    public sealed class SceneBuilder : IDisposable
    {
        readonly DtScene scene;
        readonly MeshFactory meshes;
        readonly MaterialFactory materials;
        readonly Transform parent;
        readonly GameObject?[] roots;
        readonly Dictionary<int, GameObject>?[] nodeObjects;

        public SceneBuilder(DtScene scene, Transform parent)
        {
            this.scene = scene;
            this.parent = parent;
            meshes = new MeshFactory(scene);
            materials = new MaterialFactory(scene);
            roots = new GameObject?[scene.Tabs.Count];
            nodeObjects = new Dictionary<int, GameObject>?[scene.Tabs.Count];
        }

        public DtScene Scene => scene;
        public MeshFactory Meshes => meshes;
        public int ActiveTab { get; private set; } = -1;
        public GameObject? ActiveRoot => ActiveTab >= 0 ? roots[ActiveTab] : null;

        /// <summary>지금 탭에서 원본 노드 번호의 오브젝트 (공정 재생용, 광원 등 안 만든 노드는 null)</summary>
        public GameObject? NodeObject(int index) =>
            ActiveTab >= 0 && nodeObjects[ActiveTab] is { } map && map.TryGetValue(index, out var go) ? go : null;

        public Material MaterialAt(int index) => materials.Get(index);

        /// <summary>탭 켜기 (처음이면 만듦), 다른 탭은 끔</summary>
        public GameObject Show(int tab)
        {
            for (var i = 0; i < roots.Length; i++) if (i != tab && roots[i] != null) roots[i]!.SetActive(false);
            var root = roots[tab] ??= Build(tab);
            root.SetActive(true);
            ActiveTab = tab;
            return root;
        }

        GameObject Build(int tab)
        {
            var t = scene.Tabs[tab];
            var started = Time.realtimeSinceStartup;
            var root = new GameObject($"Tab {t.Key} · {t.Name}");
            var map = nodeObjects[tab] = new Dictionary<int, GameObject>();
            root.transform.SetParent(parent, false);
            var count = 0;
            var stack = new Stack<(int Node, Transform Parent)>();
            stack.Push((t.Root, root.transform));
            while (stack.Count > 0)
            {
                var (index, p) = stack.Pop();
                var n = scene.Nodes[index];
                if (n.Kind == DtNodeKind.Light) continue;
                var go = Create(index, n, p);
                map[index] = go;
                count++;
                if (n.Children != null)
                    for (var k = n.Children.Length - 1; k >= 0; k--) stack.Push((n.Children[k], go.transform));
            }
            Debug.Log($"탭 {t.Name}: 오브젝트 {count:N0}개 ({(Time.realtimeSinceStartup - started) * 1000f:F0} ms)");
            return root;
        }

        GameObject Create(int index, DtNode n, Transform p)
        {
            var go = new GameObject(n.Name.Length > 0 ? n.Name : n.Kind.ToString());
            var tr = go.transform;
            tr.SetParent(p, false);
            if (n.Position is { Length: 3 } pos) tr.localPosition = new Vector3(pos[0], pos[1], pos[2]);
            if (n.Rotation is { Length: 4 } q) tr.localRotation = new Quaternion(q[0], q[1], q[2], q[3]);
            if (n.Scale is { Length: 3 } s) tr.localScale = new Vector3(s[0], s[1], s[2]);
            var tag = go.AddComponent<NodeTag>();
            tag.Index = index;
            tag.Info = n.Info;
            tag.Cut = n.Cut;
            tag.Fill = n.Fill;
            tag.OriginallyHidden = n.Hidden;
            if (n.IsRenderable)
            {
                tag.Mesh = n.Mesh;
                go.AddComponent<MeshFilter>().sharedMesh = meshes.Get(n.Mesh);
                var r = go.AddComponent<MeshRenderer>();
                var subs = Math.Max(1, scene.Meshes[n.Mesh].Submeshes.Count);
                var mats = new Material[subs];
                for (var i = 0; i < subs; i++)
                    mats[i] = materials.Get(n.Materials != null && n.Materials.Length > 0 ? n.Materials[Math.Min(i, n.Materials.Length - 1)] : -1);
                r.sharedMaterials = mats;
                var lines = n.Kind == DtNodeKind.Lines;
                var transparent = mats[0].renderQueue >= 2500;
                r.shadowCastingMode = lines || transparent ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = !lines;
                if (n.RenderOrder != 0) r.sortingOrder = n.RenderOrder;
            }
            if (n.Hidden) go.SetActive(false);
            return go;
        }

        /// <summary>지금 탭에서 보이는 것들의 경계 (카메라 맞춤용)</summary>
        public Bounds ActiveBounds()
        {
            var root = ActiveRoot;
            var has = false;
            var b = new Bounds(Vector3.zero, Vector3.one);
            if (root == null) return b;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null || f.sharedMesh.GetTopology(0) == MeshTopology.Lines) continue;
                if (has) b.Encapsulate(r.bounds); else { b = r.bounds; has = true; }
            }
            return b;
        }

        /// <summary>절개 보기 (HTML 의 '인큐베이터 내부'): cut 표시는 숨기고 fill 표시는 보임</summary>
        public void SetCut(bool on)
        {
            var root = ActiveRoot;
            if (root == null) return;
            foreach (var tag in root.GetComponentsInChildren<NodeTag>(true))
            {
                if (tag.Cut != null) tag.gameObject.SetActive(!on && !tag.OriginallyHidden);
                if (tag.Fill != null) tag.gameObject.SetActive(on);
            }
        }

        public void Dispose()
        {
            foreach (var r in roots) if (r != null) UnityEngine.Object.Destroy(r);
            meshes.Dispose();
            materials.Dispose();
        }
    }
}
