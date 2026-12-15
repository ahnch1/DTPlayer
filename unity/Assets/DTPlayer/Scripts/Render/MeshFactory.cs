#nullable enable
using System;
using System.Collections.Generic;
using DTPlayer.Core.Scene;
using UnityEngine;
using UnityEngine.Rendering;

namespace DTPlayer.App.Render
{
    /// <summary>DtMesh → Unity Mesh (같은 형상은 한 번만). 클릭 판정용 정점 · 삼각형 배열도 함께 보관</summary>
    public sealed class MeshFactory : IDisposable
    {
        readonly DtScene scene;
        readonly Mesh?[] meshes;
        readonly Vector3[]?[] vertices;

        public MeshFactory(DtScene scene)
        {
            this.scene = scene;
            meshes = new Mesh?[scene.Meshes.Count];
            vertices = new Vector3[]?[scene.Meshes.Count];
        }

        public Mesh Get(int index) => meshes[index] ??= Create(index);

        public DtMesh Data(int index) => scene.Meshes[index];

        public Vector3[] Vertices(int index) => vertices[index] ??= ToVectors(scene.Meshes[index].Vertices);

        Mesh Create(int index)
        {
            var d = scene.Meshes[index];
            var mesh = new Mesh { name = $"dt_mesh_{index}" };
            var v = Vertices(index);
            if (v.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = v;
            if (d.Normals != null && d.Normals.Length == d.Vertices.Length) mesh.normals = ToVectors(d.Normals);
            if (d.Uvs != null && d.Uvs.Length / 2 == v.Length) mesh.uv = ToUvs(d.Uvs);
            mesh.subMeshCount = Math.Max(1, d.Submeshes.Count);
            var topology = d.Topology == DtTopology.Lines ? MeshTopology.Lines : MeshTopology.Triangles;
            for (var i = 0; i < d.Submeshes.Count; i++) mesh.SetIndices(d.Submeshes[i], topology, i, false);
            if (d.Topology == DtTopology.Triangles && mesh.normals.Length == 0) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }

        static Vector3[] ToVectors(float[] a)
        {
            var r = new Vector3[a.Length / 3];
            for (var i = 0; i < r.Length; i++) r[i] = new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
            return r;
        }

        static Vector2[] ToUvs(float[] a)
        {
            var r = new Vector2[a.Length / 2];
            for (var i = 0; i < r.Length; i++) r[i] = new Vector2(a[i * 2], a[i * 2 + 1]);
            return r;
        }

        public void Dispose()
        {
            foreach (var m in meshes) if (m != null) UnityEngine.Object.Destroy(m);
        }
    }
}
