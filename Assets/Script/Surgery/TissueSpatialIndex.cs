using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Local-space triangle BVH. Broad phase does not need thousands of MeshColliders.</summary>
    public sealed class TissueSpatialIndex
    {
        struct Node { public Bounds bounds; public int left, right, start, count; }
        readonly TissueGeometry geometry;
        readonly List<Node> nodes = new List<Node>();
        readonly int[] order;
        readonly Bounds[] triangleBounds;
        readonly float padding;
        readonly float rayTolerance;
        public TissueSpatialIndex(TissueGeometry g, float deformationPadding)
        {
            geometry = g; padding = deformationPadding;
            order = new int[g.triangles.Count]; triangleBounds = new Bounds[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i; var t = g.triangles[i]; var b = new Bounds(g.vertices[t.a].position, Vector3.zero);
                b.Encapsulate(g.vertices[t.b].position); b.Encapsulate(g.vertices[t.c].position); triangleBounds[i] = b;
            }
            if (order.Length > 0) Build(0, order.Length);
            rayTolerance=nodes.Count>0?Mathf.Max(1e-10f,nodes[0].bounds.size.magnitude*1e-7f):1e-9f;
        }
        int Build(int start, int count)
        {
            int id = nodes.Count; nodes.Add(default);
            var bounds = triangleBounds[order[start]];
            for (int i = start + 1; i < start + count; i++) bounds.Encapsulate(triangleBounds[order[i]]);
            var node = new Node { bounds = bounds, start = start, count = count, left = -1, right = -1 };
            node.bounds.Expand(padding * 2);
            if (count > 12)
            {
                int axis = bounds.size.x > bounds.size.y ? 0 : 1; if (bounds.size.z > bounds.size[axis]) axis = 2;
                Array.Sort(order, start, count, Comparer<int>.Create((a, b) => triangleBounds[a].center[axis].CompareTo(triangleBounds[b].center[axis])));
                int half = count / 2; node.left = Build(start, half); node.right = Build(start + half, count - half); node.count = 0;
            }
            nodes[id] = node; return id;
        }
        public static Bounds LocalBounds(Bounds world, Matrix4x4 worldToLocal)
        {
            var b = new Bounds(worldToLocal.MultiplyPoint3x4(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++) b.Encapsulate(worldToLocal.MultiplyPoint3x4(world.center + Vector3.Scale(world.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return b;
        }
        public void Query(Bounds localBounds, List<int> result) { result.Clear(); if (nodes.Count > 0) QueryNode(0, localBounds, result); }
        void QueryNode(int id, Bounds b, List<int> result)
        {
            var n = nodes[id]; if (!n.bounds.Intersects(b)) return;
            if (n.count == 0) { QueryNode(n.left, b, result); QueryNode(n.right, b, result); return; }
            for (int i = n.start; i < n.start + n.count; i++) if (Expanded(triangleBounds[order[i]]).Intersects(b)) result.Add(order[i]);
        }
        Bounds Expanded(Bounds b) { b.Expand(padding * 2); return b; }
        readonly List<float> rayHits = new List<float>();
        public bool Inside(Vector3 local, int island)
        {
            rayHits.Clear(); if (nodes.Count == 0) return false;
            var ray = new Ray(local, new Vector3(0.81237f, 0.33791f, 0.47513f).normalized);
            RayNode(0, ray, island); rayHits.Sort();
            int distinct = 0; float last = float.NegativeInfinity;
            foreach (float t in rayHits) if (t - last > rayTolerance*4) { distinct++; last = t; }
            return (distinct & 1) != 0;
        }
        void RayNode(int id, Ray ray, int island)
        {
            var n = nodes[id]; if (!n.bounds.IntersectRay(ray)) return;
            if (n.count == 0) { RayNode(n.left, ray, island); RayNode(n.right, ray, island); return; }
            for (int i = n.start; i < n.start + n.count; i++)
            {
                var t = geometry.triangles[order[i]]; if (t.island != island) continue;
                if (RayTriangle(ray, geometry.vertices[t.a].position, geometry.vertices[t.b].position, geometry.vertices[t.c].position, out float d) && d > rayTolerance) rayHits.Add(d);
            }
        }
        public static bool RayTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c, out float distance)
        {
            distance = 0; var e1 = b - a; var e2 = c - a; var p = Vector3.Cross(ray.direction, e2); float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < Mathf.Max(1e-30f,Mathf.Sqrt(e1.sqrMagnitude*e2.sqrMagnitude)*1e-8f)) return false;
            float inv = 1 / det; var s = ray.origin - a; float u = Vector3.Dot(s, p) * inv;
            if (u < -0.000001f || u > 1.000001f) return false;
            var q = Vector3.Cross(s, e1); float v = Vector3.Dot(ray.direction, q) * inv;
            if (v < -0.000001f || u + v > 1.000001f) return false;
            distance = Vector3.Dot(e2, q) * inv; return distance >= 0;
        }
        public static Vector3 ClosestTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a; var ac = c - a; var ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a;
            var bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0 && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            var cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0 && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = va + vb + vc; if (Mathf.Abs(denom) < 1e-30f) return a;
            return a + ab * (vb / denom) + ac * (vc / denom);
        }
        public static float SegmentDistance(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c, out Vector3 surface, out Vector3 blade)
        {
            var delta = q - p;
            if (RayTriangle(new Ray(p, delta.normalized), a, b, c, out float d) && d <= delta.magnitude) { surface = blade = p + delta.normalized * d; return 0; }
            surface = ClosestTriangle(p, a, b, c); blade = p; float best = (surface - blade).sqrMagnitude;
            var end = ClosestTriangle(q, a, b, c); if ((end - q).sqrMagnitude < best) { surface = end; blade = q; best = (end - q).sqrMagnitude; }
            Vector3[] v = { a, b, c };
            for (int i = 0; i < 3; i++)
            {
                ClosestSegments(p, q, v[i], v[(i + 1) % 3], out var s, out var t);
                float sq = (s - t).sqrMagnitude; if (sq < best) { best = sq; blade = s; surface = t; }
            }
            return Mathf.Sqrt(best);
        }
        static void ClosestSegments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            var d1 = q1-p1; var d2 = q2-p2; var r = p1-p2; float a = Vector3.Dot(d1,d1), e = Vector3.Dot(d2,d2), f = Vector3.Dot(d2,r), s, t;
            if (a < 1e-15f && e < 1e-15f) { c1=p1;c2=p2;return; }
            if (a < 1e-15f) { s=0;t=Mathf.Clamp01(f/e); }
            else { float c=Vector3.Dot(d1,r); if(e < 1e-15f) {t=0;s=Mathf.Clamp01(-c/a);} else {float b=Vector3.Dot(d1,d2),den=a*e-b*b;s=den>1e-20f?Mathf.Clamp01((b*f-c*e)/den):0;t=(b*s+f)/e;if(t<0){t=0;s=Mathf.Clamp01(-c/a);}else if(t>1){t=1;s=Mathf.Clamp01((b-c)/a);}} }
            c1=p1+d1*s;c2=p2+d2*t;
        }
    }
}
