using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastFrontier.Art
{
    /// <summary>
    /// Low-poly mesh building with per-vertex colour (the game shaders multiply albedo by it).
    /// Front faces wind so that Cross(b - a, c - a) points out (Unity culls the other side).
    /// </summary>
    public static class MeshKit
    {
        public const int MaxVertices = 60000;

        public sealed class Builder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Color32> _c = new List<Color32>();
            private readonly List<int> _t = new List<int>();

            /// <summary>Placement of the whole prop in the final mesh (props merged per chunk use this).</summary>
            public Matrix4x4 Base = Matrix4x4.identity;
            /// <summary>Placement of the current part inside the prop; AO and sway are measured after it, before Base.</summary>
            public Matrix4x4 M = Matrix4x4.identity;
            /// <summary>Unshared vertices (facets) when true; shared vertices (soft) when false. Boxes and quads are always faceted.</summary>
            public bool Flat = true;
            public float AoFrom, AoTo = 0.5f, AoMin = 0.72f;
            /// <summary>Plant shader wind: vertex alpha goes from 255 (rigid) at SwayFrom to 255 * (1 - Sway) at SwayTo.</summary>
            public float Sway, SwayFrom, SwayTo = 1f;
            /// <summary>Faceted faces pointing up get this colour (moss on rocks, roof tops).</summary>
            public bool TopOn;
            public Color32 Top;

            public int Count { get { return _v.Count; } }

            /// <summary>Back to the defaults (geometry kept).</summary>
            public void Reset()
            {
                Base = Matrix4x4.identity;
                M = Matrix4x4.identity;
                Flat = true;
                AoFrom = 0f; AoTo = 0.5f; AoMin = 0.72f;
                Sway = 0f; SwayFrom = 0f; SwayTo = 1f;
                TopOn = false;
            }

            public void Clear()
            {
                _v.Clear(); _c.Clear(); _t.Clear();
                Reset();
            }

            public void Part(Vector3 pos, Vector3 euler, Vector3 scale)
            {
                M = Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale);
            }

            public void Part(Vector3 pos, float yaw)
            {
                M = Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            }

            public void NoPart()
            {
                M = Matrix4x4.identity;
            }

            /// <summary>Adds indexed geometry given in part space. inside != null flips every triangle to face away from it (convex shapes).</summary>
            public void Add(IList<Vector3> p, IList<Color32> col, IList<int> tri, bool twoSided, Vector3? inside)
            {
                int n = p.Count;
                var q = new Vector3[n];
                var c = new Color32[n];
                for (int i = 0; i < n; i++)
                {
                    q[i] = M.MultiplyPoint3x4(p[i]);
                    c[i] = Tone(col[i], q[i].y);
                }
                var order = new int[tri.Count - tri.Count % 3];
                for (int k = 0; k < order.Length; k += 3)
                {
                    int i0 = tri[k], i1 = tri[k + 1], i2 = tri[k + 2];
                    if (inside.HasValue)
                    {
                        Vector3 hole = M.MultiplyPoint3x4(inside.Value);
                        Vector3 normal = Vector3.Cross(q[i1] - q[i0], q[i2] - q[i0]);
                        if (Vector3.Dot(normal, (q[i0] + q[i1] + q[i2]) / 3f - hole) < 0f) { int s = i1; i1 = i2; i2 = s; }
                    }
                    order[k] = i0; order[k + 1] = i1; order[k + 2] = i2;
                }
                if (!Flat)
                {
                    int start = _v.Count;
                    for (int i = 0; i < n; i++) Emit(q[i], c[i]);
                    for (int k = 0; k < order.Length; k += 3) Tri(start + order[k], start + order[k + 1], start + order[k + 2]);
                    if (!twoSided) return;
                    // The back side gets its own vertices so its normals are not averaged away.
                    int back = _v.Count;
                    for (int i = 0; i < n; i++) Emit(q[i], c[i]);
                    for (int k = 0; k < order.Length; k += 3) Tri(back + order[k], back + order[k + 2], back + order[k + 1]);
                    return;
                }
                for (int k = 0; k < order.Length; k += 3)
                {
                    int i0 = order[k], i1 = order[k + 1], i2 = order[k + 2];
                    Color32 c0 = c[i0], c1 = c[i1], c2 = c[i2];
                    Vector3 normal = Vector3.Cross(q[i1] - q[i0], q[i2] - q[i0]);
                    float ny = normal.sqrMagnitude > 1e-12f ? normal.normalized.y : 0f;
                    if (TopOn && ny > 0.7f)
                    {
                        c0 = Tone(Top, q[i0].y); c1 = Tone(Top, q[i1].y); c2 = Tone(Top, q[i2].y);
                    }
                    else if (ny < -0.3f)
                    {
                        c0 = Palette.Shade(c0, 0.85f); c1 = Palette.Shade(c1, 0.85f); c2 = Palette.Shade(c2, 0.85f);
                    }
                    int b = _v.Count;
                    Emit(q[i0], c0); Emit(q[i1], c1); Emit(q[i2], c2);
                    Tri(b, b + 1, b + 2);
                    if (!twoSided) continue;
                    b = _v.Count;
                    Emit(q[i0], c[i0]); Emit(q[i2], c[i2]); Emit(q[i1], c[i1]);
                    Tri(b, b + 1, b + 2);
                }
            }

            public void Add(IList<Vector3> p, IList<Color32> col, IList<int> tri, bool twoSided)
            {
                Add(p, col, tri, twoSided, null);
            }

            /// <summary>Quad a-b-c-d, clockwise seen from its front.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col, bool twoSided)
            {
                Quad(a, b, c, d, col, col, col, col, twoSided);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd, bool twoSided)
            {
                bool flat = Flat;
                Flat = true;
                Add(new[] { a, b, c, d }, new[] { ca, cb, cc, cd }, QuadTris, twoSided, null);
                Flat = flat;
            }

            /// <summary>Rectangle at c spanned by ±u, ±v; its front faces Cross(v, u).</summary>
            public void Face(Vector3 c, Vector3 u, Vector3 v, Color32 col, bool twoSided)
            {
                Quad(c - u - v, c - u + v, c + u + v, c + u - v, col, twoSided);
            }

            /// <summary>Axis-aligned box (in part space) around center; bottom face skipped unless asked (the camera looks down).</summary>
            public void Box(Vector3 center, Vector3 size, Color32 side, Color32 top, bool bottom)
            {
                Vector3 h = size * 0.5f;
                Vector3 x = new Vector3(h.x, 0f, 0f), y = new Vector3(0f, h.y, 0f), z = new Vector3(0f, 0f, h.z);
                Face(center + y, x, z, top, false);
                if (bottom) Face(center - y, z, x, Palette.Shade(side, 0.8f), false);
                Face(center + x, z, y, side, false);
                Face(center - x, y, z, side, false);
                Face(center + z, y, x, side, false);
                Face(center - z, x, y, side, false);
            }

            public void Box(Vector3 center, Vector3 size, Color32 col)
            {
                Box(center, size, col, col, false);
            }

            /// <summary>Vertical n-gon frustum standing on baseCenter: cylinder (r0 = r1), cone (r1 = 0), with caps.</summary>
            public void Prism(Vector3 baseCenter, int sides, float r0, float r1, float h, Color32 bottomCol, Color32 topCol, bool bottomCap, Color32? cap = null)
            {
                sides = Math.Max(3, sides);
                var p = new Vector3[sides * 2];
                var col = new Color32[sides * 2];
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    p[i] = baseCenter + new Vector3(r0 * cs, 0f, r0 * sn);
                    p[sides + i] = baseCenter + new Vector3(r1 * cs, h, r1 * sn);
                    col[i] = bottomCol;
                    col[sides + i] = topCol;
                }
                var tri = new List<int>(sides * 6);
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    tri.Add(i); tri.Add(sides + i); tri.Add(sides + j);
                    tri.Add(i); tri.Add(sides + j); tri.Add(j);
                }
                Add(p, col, tri, false);
                if (r1 > 0.0001f) Cap(baseCenter + new Vector3(0f, h, 0f), p, sides, sides, cap ?? topCol, true);
                if (bottomCap && r0 > 0.0001f) Cap(baseCenter, p, 0, sides, cap ?? Palette.Shade(bottomCol, 0.8f), false);
            }

            private void Cap(Vector3 center, Vector3[] ring, int from, int sides, Color32 col, bool up)
            {
                var p = new Vector3[sides + 1];
                var c = new Color32[sides + 1];
                p[0] = center; c[0] = col;
                for (int i = 0; i < sides; i++) { p[i + 1] = ring[from + i]; c[i + 1] = col; }
                var tri = new List<int>(sides * 3);
                for (int i = 0; i < sides; i++)
                {
                    int a = 1 + i, b = 1 + (i + 1) % sides;
                    tri.Add(0);
                    tri.Add(up ? b : a);
                    tri.Add(up ? a : b);
                }
                bool flat = Flat;
                Flat = true;
                Add(p, c, tri, false);
                Flat = flat;
            }

            /// <summary>n-gon rod from a to b (radius r0 at a, r1 at b), capped at b.</summary>
            public void Rod(Vector3 a, Vector3 b, float r0, float r1, int sides, Color32 colA, Color32 colB)
            {
                Vector3 d = b - a;
                float len = d.magnitude;
                if (len < 1e-5f) return;
                Matrix4x4 keep = M;
                M = keep * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d / len), Vector3.one);
                Prism(Vector3.zero, sides, r0, r1, len, colA, colB, false);
                M = keep;
            }

            /// <summary>Jittered icosphere (subdiv 0: 20 tris, 1: 80 tris) with radii r; colour fades bottom to top.</summary>
            public void Blob(Vector3 center, Vector3 r, int subdiv, float jitter, int seed, Color32 bottomCol, Color32 topCol)
            {
                List<Vector3> unit;
                List<int> tri;
                Sphere(Mathf.Clamp(subdiv, 0, 2), out unit, out tri);
                var rnd = new System.Random(seed);
                var p = new Vector3[unit.Count];
                var col = new Color32[unit.Count];
                for (int i = 0; i < unit.Count; i++)
                {
                    Vector3 u = unit[i];
                    float k = 1f + ((float)rnd.NextDouble() * 2f - 1f) * jitter;
                    p[i] = center + Vector3.Scale(u, r) * k;
                    col[i] = Palette.Mix(bottomCol, topCol, (u.y + 1f) * 0.5f);
                }
                Add(p, col, tri, false, center);
            }

            /// <summary>Two-sided leaf: a diamond from root to tip, widest half-way (side = half width vector).</summary>
            public void Leaf(Vector3 root, Vector3 tip, Vector3 side, Color32 rootCol, Color32 tipCol)
            {
                Vector3 mid = (root + tip) * 0.5f;
                Color32 midCol = Palette.Mix(rootCol, tipCol, 0.5f);
                Quad(root, mid - side, tip, mid + side, rootCol, midCol, tipCol, midCol, true);
            }

            /// <summary>Two-sided blade: a triangle with its base at root (±side) and its point at tip.</summary>
            public void Blade(Vector3 root, Vector3 tip, Vector3 side, Color32 rootCol, Color32 tipCol)
            {
                bool flat = Flat;
                Flat = true;
                Add(new[] { root - side, tip, root + side }, new[] { rootCol, tipCol, rootCol }, BladeTris, true, null);
                Flat = flat;
            }

            /// <summary>Convex polygon (XY, part space) extruded from z0 to z1.</summary>
            public void Extrude(Vector2[] poly, float z0, float z1, Color32 face, Color32 side)
            {
                int n = poly.Length;
                if (n < 3) return;
                Vector2 mid = Vector2.zero;
                for (int i = 0; i < n; i++) mid += poly[i];
                mid /= n;
                Vector3 inside = new Vector3(mid.x, mid.y, (z0 + z1) * 0.5f);
                var p = new List<Vector3>(n * 2);
                var c = new List<Color32>(n * 2);
                for (int i = 0; i < n; i++) { p.Add(new Vector3(poly[i].x, poly[i].y, z0)); c.Add(face); }
                for (int i = 0; i < n; i++) { p.Add(new Vector3(poly[i].x, poly[i].y, z1)); c.Add(face); }
                var tri = new List<int>();
                for (int i = 1; i + 1 < n; i++)
                {
                    tri.Add(0); tri.Add(i); tri.Add(i + 1);
                    tri.Add(n); tri.Add(n + i); tri.Add(n + i + 1);
                }
                bool flat = Flat;
                Flat = true;
                Add(p, c, tri, false, inside);
                var sp = new List<Vector3>();
                var sc = new List<Color32>();
                var st = new List<int>();
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, b = sp.Count;
                    sp.Add(p[i]); sp.Add(p[j]); sp.Add(p[n + j]); sp.Add(p[n + i]);
                    sc.Add(side); sc.Add(side); sc.Add(side); sc.Add(side);
                    st.Add(b); st.Add(b + 1); st.Add(b + 2); st.Add(b); st.Add(b + 2); st.Add(b + 3);
                }
                Add(sp, sc, st, false, inside);
                Flat = flat;
            }

            /// <summary>Half tube along Z (a wagon hood) from z0 to z1 (z0 &lt; z1): arc of radius r over XY, outer and inner side.</summary>
            public void Arch(Vector3 center, float r, float z0, float z1, int segments, Color32 col, Color32 inner)
            {
                var p = new List<Vector3>();
                var c = new List<Color32>();
                var tri = new List<int>();
                for (int i = 0; i <= segments; i++)
                {
                    float a = Mathf.PI * i / segments;
                    Vector3 o = center + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
                    p.Add(new Vector3(o.x, o.y, z0)); p.Add(new Vector3(o.x, o.y, z1));
                    c.Add(col); c.Add(col);
                }
                for (int i = 0; i < segments; i++)
                {
                    int a = i * 2;
                    tri.Add(a); tri.Add(a + 2); tri.Add(a + 3);
                    tri.Add(a); tri.Add(a + 3); tri.Add(a + 1);
                }
                Vector3 axis = new Vector3(center.x, center.y, (z0 + z1) * 0.5f);
                Add(p, c, tri, false, axis);
                var ci = new List<Color32>(c.Count);
                for (int i = 0; i < c.Count; i++) ci.Add(inner);
                // Inner side: tri is outward-wound when z0 < z1, so its reverse faces the axis.
                var tin = new List<int>(tri.Count);
                for (int k = 0; k < tri.Count; k += 3) { tin.Add(tri[k]); tin.Add(tri[k + 2]); tin.Add(tri[k + 1]); }
                Add(p, ci, tin, false, null);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh();
                mesh.name = "LF_" + name;
                if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(_v);
                mesh.SetColors(_c);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            private Color32 Tone(Color32 col, float y)
            {
                float ao = AoTo > AoFrom ? Mathf.Lerp(AoMin, 1f, Mathf.Clamp01((y - AoFrom) / (AoTo - AoFrom))) : 1f;
                Color32 o = ao < 0.999f ? Palette.Shade(col, ao) : col;
                float sway = Sway > 0f && SwayTo > SwayFrom ? Sway * Mathf.Clamp01((y - SwayFrom) / (SwayTo - SwayFrom)) : 0f;
                o.a = (byte)Mathf.RoundToInt(255f * (1f - Mathf.Clamp01(sway)));
                return o;
            }

            private void Emit(Vector3 partSpace, Color32 c)
            {
                _v.Add(Base.MultiplyPoint3x4(partSpace));
                _c.Add(c);
            }

            private void Tri(int a, int b, int c)
            {
                _t.Add(a); _t.Add(b); _t.Add(c);
            }
        }

        private static readonly int[] QuadTris = { 0, 1, 2, 0, 2, 3 };
        private static readonly int[] BladeTris = { 0, 1, 2 };
        private static readonly Dictionary<int, List<Vector3>> SphereVerts = new Dictionary<int, List<Vector3>>();
        private static readonly Dictionary<int, List<int>> SphereTris = new Dictionary<int, List<int>>();

        /// <summary>Unit icosphere, outward winding (cached per subdivision level).</summary>
        private static void Sphere(int subdiv, out List<Vector3> verts, out List<int> tris)
        {
            if (SphereVerts.TryGetValue(subdiv, out verts) && SphereTris.TryGetValue(subdiv, out tris)) return;
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdiv; s++)
            {
                var mids = new Dictionary<long, int>();
                var next = new List<int>(tris.Count * 4);
                for (int k = 0; k < tris.Count; k += 3)
                {
                    int a = tris[k], b = tris[k + 1], c = tris[k + 2];
                    int ab = Mid(verts, mids, a, b), bc = Mid(verts, mids, b, c), ca = Mid(verts, mids, c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            for (int k = 0; k < tris.Count; k += 3)
            {
                Vector3 a = verts[tris[k]], b = verts[tris[k + 1]], c = verts[tris[k + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f)
                {
                    int s = tris[k + 1]; tris[k + 1] = tris[k + 2]; tris[k + 2] = s;
                }
            }
            SphereVerts[subdiv] = verts;
            SphereTris[subdiv] = tris;
        }

        private static int Mid(List<Vector3> verts, Dictionary<long, int> mids, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            int i;
            if (mids.TryGetValue(key, out i)) return i;
            verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
            mids[key] = verts.Count - 1;
            return verts.Count - 1;
        }
    }
}
