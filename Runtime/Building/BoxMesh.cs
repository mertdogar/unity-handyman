using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    // Collects axis-aligned boxes, flat strips and fans into one mesh. UVs are in metres, so tiling materials line up across pieces.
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
            var tris = Triangles(submesh);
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

        // A strip facing up between two rows of points, a[i] across from b[i].
        public void Strip(IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b, int submesh = 0)
        {
            var tris = Triangles(submesh);
            int start = vertices.Count;
            for (int k = 0; k < a.Count; k++)
                foreach (var q in new[] { a[k], b[k] })
                {
                    vertices.Add(q);
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(q.x, q.z));
                }
            for (int k = 0; k + 1 < a.Count; k++)
            {
                int i = start + 2 * k;
                if (Vector3.Cross(b[k] - a[k], a[k + 1] - a[k]).y > 0) tris.AddRange(new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 });
                else tris.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
            }
        }

        // A flat fan facing up from a centre to each pair of neighbouring points of a closed ring around it.
        public void Fan(Vector3 centre, IReadOnlyList<Vector3> ring, int submesh = 0)
        {
            var tris = Triangles(submesh);
            int c = vertices.Count;
            foreach (var q in new[] { centre }.Concat(ring))
            {
                vertices.Add(q);
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(q.x, q.z));
            }
            for (int k = 0; k < ring.Count; k++)
            {
                int i = c + 1 + k, j = c + 1 + (k + 1) % ring.Count;
                if (Vector3.Cross(ring[k] - centre, ring[(k + 1) % ring.Count] - centre).y > 0) tris.AddRange(new[] { c, i, j });
                else tris.AddRange(new[] { c, j, i });
            }
        }

        List<int> Triangles(int submesh)
        {
            while (submeshes.Count <= submesh) submeshes.Add(new List<int>());
            return submeshes[submesh];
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
