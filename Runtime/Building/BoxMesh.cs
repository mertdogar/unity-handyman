using System.Collections.Generic;
using UnityEngine;

namespace Handyman
{
    // Collects axis-aligned boxes into one mesh. UVs are in metres, so tiling materials line up across pieces.
    internal sealed class BoxMesh
    {
        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<List<int>> submeshes = new();

        static readonly (Vector3 n, Vector3 u, Vector3 v)[] Faces =
        {
            (Vector3.right, Vector3.forward, Vector3.up), (Vector3.left, Vector3.forward, Vector3.up),
            (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.forward),
            (Vector3.forward, Vector3.right, Vector3.up), (Vector3.back, Vector3.right, Vector3.up),
        };

        public void Add(Vector3 center, Vector3 size, int submesh = 0)
        {
            while (submeshes.Count <= submesh) submeshes.Add(new List<int>());
            var tris = submeshes[submesh];
            Vector3 h = size / 2;
            foreach (var (n, u, v) in Faces)
            {
                Vector3 c = center + Vector3.Scale(n, h), du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                var p = new[] { c - du - dv, c - du + dv, c + du + dv, c + du - dv };
                int i = vertices.Count;
                foreach (var q in p)
                {
                    vertices.Add(q);
                    normals.Add(n);
                    uvs.Add(new Vector2(Vector3.Dot(q, u), Vector3.Dot(q, v)));
                }
                bool clockwise = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), n) > 0;
                if (clockwise) tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(vertices);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; i++) m.SetTriangles(submeshes[i], i);
            m.RecalculateBounds();
            return m;
        }
    }
}
