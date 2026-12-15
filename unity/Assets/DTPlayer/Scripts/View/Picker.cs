#nullable enable
using System.Collections.Generic;
using DTPlayer.App.Render;
using DTPlayer.Core.Scene;
using UnityEngine;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 클릭한 부품 찾기 (충돌체 없이): 보이는 메시의 경계 상자로 먼저 거르고, 가까운 것부터 삼각형과 광선 교차 검사.
    /// 맞은 노드나 부모의 출처 정보(DtInfo)를 돌려줌 — HTML 트윈의 클릭 = 출처 표시와 같음.
    /// </summary>
    public static class Picker
    {
        public readonly struct Hit
        {
            public readonly NodeTag Node;
            public readonly DtInfo? Info;
            public readonly Vector3 Point;
            public Hit(NodeTag node, DtInfo? info, Vector3 point) { Node = node; Info = info; Point = point; }
        }

        public static Hit? Pick(SceneBuilder builder, Camera cam, Vector2 screenPos)
        {
            var root = builder.ActiveRoot;
            if (root == null) return null;
            var ray = cam.ScreenPointToRay(screenPos);
            var candidates = new List<(float Dist, MeshRenderer R, NodeTag Tag)>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.TryGetComponent<NodeTag>(out var tag) || tag.Mesh < 0) continue;
                if (builder.Meshes.Data(tag.Mesh).Topology != DtTopology.Triangles) continue;
                if (r.bounds.IntersectRay(ray, out var d)) candidates.Add((d, r, tag));
            }
            candidates.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            var best = float.MaxValue;
            NodeTag? hitTag = null;
            var hitPoint = Vector3.zero;
            foreach (var (dist, r, tag) in candidates)
            {
                if (dist > best) break;   // 상자가 더 멀면 그 안의 삼각형도 더 멂
                if (Intersect(builder, tag, r.transform, ray, out var t) && t < best)
                {
                    best = t;
                    hitTag = tag;
                    hitPoint = ray.GetPoint(t);
                }
            }
            return hitTag == null ? (Hit?)null : new Hit(hitTag, hitTag.FindInfo(), hitPoint);
        }

        static bool Intersect(SceneBuilder builder, NodeTag tag, Transform tr, Ray worldRay, out float worldDist)
        {
            worldDist = float.MaxValue;
            var toLocal = tr.worldToLocalMatrix;
            var o = toLocal.MultiplyPoint3x4(worldRay.origin);
            var dir = toLocal.MultiplyVector(worldRay.direction);
            var v = builder.Meshes.Vertices(tag.Mesh);
            var found = false;
            var bestLocal = float.MaxValue;
            foreach (var tris in builder.Meshes.Data(tag.Mesh).Submeshes)
                for (var i = 0; i + 2 < tris.Length; i += 3)
                    if (RayTriangle(o, dir, v[tris[i]], v[tris[i + 1]], v[tris[i + 2]], out var t) && t < bestLocal)
                    {
                        bestLocal = t;
                        found = true;
                    }
            if (!found) return false;
            var local = o + dir * bestLocal;
            worldDist = Vector3.Distance(worldRay.origin, tr.localToWorldMatrix.MultiplyPoint3x4(local));
            return true;
        }

        /// <summary>Möller–Trumbore (양면)</summary>
        static bool RayTriangle(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            var e1 = b - a;
            var e2 = c - a;
            var p = Vector3.Cross(d, e2);
            var det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f) return false;
            var inv = 1f / det;
            var s = o - a;
            var u = Vector3.Dot(s, p) * inv;
            if (u < 0f || u > 1f) return false;
            var q = Vector3.Cross(s, e1);
            var w = Vector3.Dot(d, q) * inv;
            if (w < 0f || u + w > 1f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 0f;
        }
    }
}
