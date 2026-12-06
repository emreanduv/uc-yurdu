using System.Collections.Generic;
using UnityEngine;

namespace UcYurdu
{
    // Procedural meshes with world-scaled UVs, so real textures never stretch.
    public static class MeshGen
    {
        // Surface of revolution around +Y. profile: (radius, height) from bottom to top. tile = metres per texture repeat.
        public static Mesh Lathe(Vector2[] profile, int seg, float tile, float jag = 0f, int seed = 0)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var rng = new System.Random(seed);
            float[] jags = new float[seg + 1];
            for (int s = 0; s <= seg; s++) jags[s] = s == seg ? jags[0] : (float)rng.NextDouble();
            float vAcc = 0;
            for (int r = 0; r < profile.Length; r++)
            {
                if (r > 0) vAcc += Vector2.Distance(profile[r], profile[r - 1]);
                float circ = 2 * Mathf.PI * Mathf.Max(0.3f, profile[r].x);
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    float rad = profile[r].x * (1f + jag * (jags[s] - 0.5f) * ((r % 2 == 0) ? 1f : 0.4f));
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, profile[r].y, Mathf.Sin(a) * rad));
                    uvs.Add(new Vector2(s / (float)seg * Mathf.Round(Mathf.Max(1f, circ / tile)), vAcc / tile));
                }
            }
            int row = seg + 1;
            for (int r = 0; r < profile.Length - 1; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * row + s, b = a + 1, c = a + row, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var m = new Mesh();
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        public static Mesh Cylinder(float r0, float r1, float h, int seg, float tile)
            => Lathe(new[] { new Vector2(0.001f, 0), new Vector2(r0, 0), new Vector2(r0, 0.001f), new Vector2(r1, h), new Vector2(r1, h + 0.001f), new Vector2(0.001f, h + 0.001f) }, seg, tile);

        public static Mesh Cone(float r, float h, int seg, float tile, float sag = 0f)
        {
            var p = new List<Vector2> { new Vector2(0.001f, 0), new Vector2(r, 0) };
            for (int i = 1; i <= 6; i++) { float t = i / 6f; p.Add(new Vector2(r * (1 - t), h * t + Mathf.Sin(t * Mathf.PI) * -sag)); }
            p[p.Count - 1] = new Vector2(0.001f, h);
            return Lathe(p.ToArray(), seg, tile);
        }

        // Unit-size box with world-scaled UVs.
        public static Mesh Box(Vector3 size, float tile)
        {
            var m = new Mesh();
            Vector3 h = size * 0.5f;
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var verts = new Vector3[24]; var norms = new Vector3[24]; var uvs = new Vector2[24]; var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                Vector3 nf = n[f];
                Vector3 u = Mathf.Abs(nf.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, nf);
                Vector3 v = Vector3.Cross(nf, u);
                float su = Mathf.Abs(Vector3.Dot(u, size)), sv = Mathf.Abs(Vector3.Dot(v, size));
                Vector3 c = Vector3.Scale(nf, h);
                Vector3 hu = u * su * 0.5f, hv = v * sv * 0.5f;
                int b = f * 4;
                verts[b] = c - hu - hv; verts[b + 1] = c + hu - hv; verts[b + 2] = c + hu + hv; verts[b + 3] = c - hu + hv;
                uvs[b] = new Vector2(0, 0); uvs[b + 1] = new Vector2(su / tile, 0); uvs[b + 2] = new Vector2(su / tile, sv / tile); uvs[b + 3] = new Vector2(0, sv / tile);
                for (int k = 0; k < 4; k++) norms[b + k] = nf;
                int t = f * 6;
                tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2; tris[t + 3] = b; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
            }
            m.vertices = verts; m.normals = norms; m.uv = uvs; m.triangles = tris;
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        // Flat quad lying on the ground (normal up), centred, size x by z.
        public static Mesh Quad(float x, float z, float tile = 0f)
        {
            var m = new Mesh();
            float ux = tile > 0 ? x / tile : 1, uz = tile > 0 ? z / tile : 1;
            m.vertices = new[] { new Vector3(-x / 2, 0, -z / 2), new Vector3(x / 2, 0, -z / 2), new Vector3(x / 2, 0, z / 2), new Vector3(-x / 2, 0, z / 2) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(ux, 0), new Vector2(ux, uz), new Vector2(0, uz) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        // A conifer crown: many stacked, ragged skirts of needles drooping outward from the trunk.
        public static Mesh Conifer(float height, float radius, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            int tiers = 8, seg = 20;
            for (int t = 0; t < tiers; t++)
            {
                float f = t / (float)(tiers - 1);
                float baseY = height * (0.2f + f * 0.66f);
                float r = radius * Mathf.Lerp(1f, 0.16f, f) * (0.9f + 0.2f * R());
                float topY = baseY + height * Mathf.Lerp(0.2f, 0.16f, f);
                int apex = verts.Count;
                verts.Add(new Vector3(0, topY, 0)); uvs.Add(new Vector2(0.5f, 1f));
                int mid = verts.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = (s % seg) / (float)seg * Mathf.PI * 2f + t * 0.37f;
                    float rr = r * 0.55f * (0.9f + 0.2f * R());
                    verts.Add(new Vector3(Mathf.Cos(a) * rr, baseY + (topY - baseY) * 0.35f, Mathf.Sin(a) * rr)); uvs.Add(new Vector2(s / (float)seg * 4f, 0.5f));
                }
                int tip = verts.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = (s % seg) / (float)seg * Mathf.PI * 2f + t * 0.37f;
                    bool point = s % 2 == 0;
                    float rr = r * (point ? 1f + 0.25f * R() : 0.78f + 0.1f * R());
                    float droop = point ? -0.22f * r - 0.1f * R() : -0.05f * r;
                    verts.Add(new Vector3(Mathf.Cos(a) * rr, baseY + droop, Mathf.Sin(a) * rr)); uvs.Add(new Vector2(s / (float)seg * 4f, 0f));
                }
                for (int s = 0; s < seg; s++)
                {
                    tris.Add(apex); tris.Add(mid + s + 1); tris.Add(mid + s);
                    tris.Add(mid + s); tris.Add(mid + s + 1); tris.Add(tip + s + 1);
                    tris.Add(mid + s); tris.Add(tip + s + 1); tris.Add(tip + s);
                }
                // dark underside
                int us = verts.Count;
                verts.Add(new Vector3(0, baseY + r * 0.15f, 0)); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s <= seg; s++) { verts.Add(verts[tip + s]); uvs.Add(uvs[tip + s]); }
                for (int s = 0; s < seg; s++) { tris.Add(us); tris.Add(us + 1 + s); tris.Add(us + 2 + s); }
            }
            var m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            var nr = m.normals;
            for (int i = 0; i < nr.Length; i++) { var o = verts[i]; o.y = (o.y - height * 0.5f) * 0.5f; nr[i] = Vector3.Slerp(nr[i], o.normalized, 0.5f); }
            m.normals = nr;
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
