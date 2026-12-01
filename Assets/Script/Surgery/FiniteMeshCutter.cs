using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    public enum CutResult { NoIntersection, Changed, Uncuttable, GeometryLimit, UnsupportedBoundary }

    /// <summary>The original surface removed by a committed cut. Positions and normals are mesh-local.</summary>
    public readonly struct CutSurface
    {
        public readonly int material;
        public readonly Vector3 point, normal;
        public readonly float worldArea;
        public readonly Vector3[] boundary;
        public CutSurface(int material, Vector3 point, Vector3 normal, float worldArea, Vector3[] boundary = null)
        { this.material = material; this.point = point; this.normal = normal; this.worldArea = worldArea; this.boundary = boundary; }
    }

    /// <summary>
    /// Subtracts a finite, thin blade volume, not an infinite slicing plane.
    /// Closed meshes receive planar interior caps; open shells receive short wound walls.
    /// Changes are transactional: a failed cut leaves the source geometry untouched.
    /// </summary>
    public static class FiniteMeshCutter
    {
        struct Segment
        {
            public Vector3 a, b, normal;
            public int island;
        }
        const float Epsilon = 0.0000005f;

        public static CutResult Subtract(TissueGeometry source, TissueSpatialIndex spatial, Matrix4x4 localToWorld,
            BladeVolume blade, Func<int, bool> canCut, int interiorMaterial, float wallThickness,
            int vertexLimit, int triangleLimit, out TissueGeometry result, List<CutSurface> cutSurfaces = null)
        {
            result = null;
            var candidates = new List<int>();
            spatial.Query(TissueSpatialIndex.LocalBounds(blade.bounds, localToWorld.inverse), candidates);
            if (candidates.Count == 0) return CutResult.NoIntersection;
            var candidateSet = new HashSet<int>(candidates);
            var output = new TissueGeometry { materialCount = Mathf.Max(source.materialCount, interiorMaterial + 1), closed = source.closed };
            output.vertices.AddRange(source.vertices);
            var segments = new List<Segment>[6]; for (int f = 0; f < 6; f++) segments[f] = new List<Segment>();
            var touched = new HashSet<int>(); bool changed = false;
            // Keep feedback transactional too: rejected geometry must never create bleeding.
            var removed = cutSurfaces != null ? new List<CutSurface>() : null;
            for (int i = 0; i < source.triangles.Count; i++)
            {
                var t = source.triangles[i];
                if (!candidateSet.Contains(i)) { output.triangles.Add(t); continue; }
                var original = new List<TissueVertex> { source.vertices[t.a], source.vertices[t.b], source.vertices[t.c] };
                var inside = original;
                for (int f = 0; f < 6 && inside.Count >= 3; f++) inside = Clip(inside, f, blade, localToWorld, true);
                if (inside.Count < 3 || PolygonArea(inside) < 1e-22f) { output.triangles.Add(t); continue; }
                if (!canCut(t.material)) return CutResult.Uncuttable;
                changed = true; touched.Add(t.island);
                if (removed != null)
                {
                    Vector3 point = Vector3.zero, normal = Vector3.zero;
                    foreach (var vertex in inside) { point += vertex.position; normal += vertex.normal; }
                    if (normal.sqrMagnitude < 1e-12f)
                        normal = Vector3.Cross(original[1].position-original[0].position, original[2].position-original[0].position);
                    float area = 0;
                    var origin = localToWorld.MultiplyPoint3x4(inside[0].position);
                    for (int j = 1; j + 1 < inside.Count; j++)
                        area += Vector3.Cross(localToWorld.MultiplyPoint3x4(inside[j].position)-origin,
                            localToWorld.MultiplyPoint3x4(inside[j+1].position)-origin).magnitude * 0.5f;
                    var boundary=new Vector3[inside.Count];for(int j=0;j<inside.Count;j++)boundary[j]=inside[j].position;
                    removed.Add(new CutSurface(t.material, point / inside.Count, normal.normalized, area,boundary));
                }
                // Existing shell wound walls can be trimmed, but must not extrude more walls.
                // Re-extruding them makes overlapping incision strokes grow geometry recursively.
                if(source.closed || t.material != interiorMaterial)
                for (int e = 0; e < inside.Count; e++)
                {
                    var a = inside[e]; var b = inside[(e + 1) % inside.Count];
                    var wa = localToWorld.MultiplyPoint3x4(a.position); var wb = localToWorld.MultiplyPoint3x4(b.position);
                    if ((wa - wb).sqrMagnitude < Epsilon * Epsilon) continue;
                    for (int f = 0; f < 6; f++)
                        if (Mathf.Abs(blade.Distance(f, wa)) < Epsilon * 4 && Mathf.Abs(blade.Distance(f, wb)) < Epsilon * 4)
                            segments[f].Add(new Segment { a = wa, b = wb, normal = localToWorld.inverse.transpose.MultiplyVector((a.normal + b.normal).normalized).normalized, island = t.island });
                }
                // A triangle minus a convex volume is partitioned into non-overlapping convex polygons.
                var remaining = original;
                for (int f = 0; f < 6 && remaining.Count >= 3; f++)
                {
                    var outside = Clip(remaining, f, blade, localToWorld, false);
                    AddPolygon(output, outside, t.material, t.island);
                    remaining = Clip(remaining, f, blade, localToWorld, true);
                }
                // Original vertices are still referenced by triangles not visited yet.
                // Validate live vertex count only after the entire surface is remapped.
                if (output.triangles.Count > triangleLimit) return CutResult.GeometryLimit;
            }
            if (!changed || output.triangles.Count == 0) return CutResult.NoIntersection;
            for (int f = 0; f < 6; f++)
            {
                if (source.closed)
                {
                    foreach (int island in touched)
                        if (!CapFace(output, spatial, segments[f], island, f, blade, localToWorld, interiorMaterial)) return CutResult.UnsupportedBoundary;
                }
                else if (wallThickness > 0)
                {
                    foreach (var s in segments[f]) AddWall(output, s, localToWorld.inverse, wallThickness, interiorMaterial);
                }
                if (output.triangles.Count > triangleLimit) return CutResult.GeometryLimit;
            }
            // Drop unused original vertices and keep subsequent cuts bounded by actual live geometry.
            var compact=output.Compact();
            if(compact.vertices.Count>vertexLimit)return CutResult.GeometryLimit;
            result=compact;
            if (removed != null) cutSurfaces.AddRange(removed);
            return CutResult.Changed;
        }

        static List<TissueVertex> Clip(List<TissueVertex> polygon, int face, BladeVolume b, Matrix4x4 matrix, bool keepInside)
        {
            var output = new List<TissueVertex>(polygon.Count + 1); if (polygon.Count == 0) return output;
            var previous = polygon[polygon.Count - 1]; float dp = b.Distance(face, matrix.MultiplyPoint3x4(previous.position));
            foreach (var current in polygon)
            {
                float dc = b.Distance(face, matrix.MultiplyPoint3x4(current.position));
                bool a = keepInside ? dp <= 0 : dp >= 0, c = keepInside ? dc <= 0 : dc >= 0;
                if (a != c && Mathf.Abs(dp - dc) > 1e-20f) output.Add(TissueVertex.Lerp(previous, current, Mathf.Clamp01(dp / (dp - dc))));
                if (c) output.Add(current);
                previous = current; dp = dc;
            }
            return output;
        }
        static float PolygonArea(List<TissueVertex> p)
        {
            float a = 0; for (int i = 1; i + 1 < p.Count; i++) a += Vector3.Cross(p[i].position-p[0].position,p[i+1].position-p[0].position).magnitude * 0.5f; return a;
        }
        static void AddPolygon(TissueGeometry g, List<TissueVertex> p, int material, int island)
        {
            if (p.Count < 3) return;
            int first = g.vertices.Count; g.vertices.AddRange(p);
            for (int i = 1; i + 1 < p.Count; i++)
                if (Vector3.Cross(p[i].position - p[0].position, p[i+1].position-p[0].position).sqrMagnitude > 1e-36f)
                    g.triangles.Add(new TissueTriangle(first, first+i, first+i+1, material, island));
        }
        static void AddWall(TissueGeometry g, Segment s, Matrix4x4 inverse, float thickness, int material)
        {
            var a = inverse.MultiplyPoint3x4(s.a); var b = inverse.MultiplyPoint3x4(s.b);
            var offset = inverse.MultiplyVector(-s.normal * thickness);
            var normal = Vector3.Cross(b-a, offset).normalized;
            int i = g.vertices.Count;
            Vector3[] points = { a, b, b+offset, a+offset };
            for (int v = 0; v < 4; v++) g.vertices.Add(new TissueVertex { position = points[v], rest = points[v], normal = normal, uv = new Vector2((v==1||v==2)?1:0,v>=2?1:0), tangent = new Vector4(1,0,0,1) });
            g.triangles.Add(new TissueTriangle(i,i+1,i+2,material,s.island));g.triangles.Add(new TissueTriangle(i,i+2,i+3,material,s.island));
        }
        static bool CapFace(TissueGeometry output, TissueSpatialIndex spatial, List<Segment> input, int island, int face, BladeVolume blade, Matrix4x4 matrix, int material)
        {
            int axis=face/2, u=(axis+1)%3, v=(axis+2)%3; float sign=face%2==0?1:-1;
            var segments = new List<Segment>(); foreach (var s in input) if(s.island==island) segments.Add(s);
            // Complete the intersection contour along the four edges of this cutter face.
            // Midpoint inside-tests retain cavities, multiple loops, and concave cross-sections.
            for (int edge=0;edge<4;edge++)
            {
                int moving=edge<2?u:v, fixedAxis=edge<2?v:u; float fixedSign=(edge%2==0)?-1:1;
                var start=Vector3.zero;start[axis]=sign*blade.extents[axis];start[fixedAxis]=fixedSign*blade.extents[fixedAxis];start[moving]=-blade.extents[moving];
                var end=start;end[moving]=blade.extents[moving];
                var values=new List<float>{start[moving],end[moving]};
                foreach(var s in segments)
                {
                    var pa=blade.ToLocal(s.a);var pb=blade.ToLocal(s.b);
                    if(Mathf.Abs(pa[fixedAxis]-start[fixedAxis])<Epsilon*8)values.Add(Mathf.Clamp(pa[moving],start[moving],end[moving]));
                    if(Mathf.Abs(pb[fixedAxis]-start[fixedAxis])<Epsilon*8)values.Add(Mathf.Clamp(pb[moving],start[moving],end[moving]));
                }
                values.Sort();
                for(int j=0;j+1<values.Count;j++)
                {
                    if(values[j+1]-values[j]<Epsilon)continue;
                    var p=start; p[moving]=(values[j]+values[j+1])*0.5f;
                    if(!spatial.Inside(matrix.inverse.MultiplyPoint3x4(blade.ToWorld(p)),island))continue;
                    var a=start;var b=start;a[moving]=values[j];b[moving]=values[j+1];
                    segments.Add(new Segment{a=blade.ToWorld(a),b=blade.ToWorld(b),island=island});
                }
            }
            if(segments.Count==0)return true;
            // Scan-convert contour spans into trapezoids. Even/odd spans support holes without
            // filling the lumen of a hollow organ, unlike a triangle fan.
            var ys=new List<float>();foreach(var s in segments){ys.Add(blade.ToLocal(s.a)[v]);ys.Add(blade.ToLocal(s.b)[v]);}ys.Sort();
            var cuts=new List<float>();foreach(float y in ys)if(cuts.Count==0||y-cuts[cuts.Count-1]>Epsilon)cuts.Add(y);
            var crosses=new List<(float x, Segment s)>();
            var wn=-blade.Axis(axis)*sign; var ln=matrix.transpose.MultiplyVector(wn).normalized;
            for(int row=0;row+1<cuts.Count;row++)
            {
                float y0=cuts[row],y1=cuts[row+1],mid=(y0+y1)*0.5f;crosses.Clear();
                foreach(var s in segments)
                {
                    var a=blade.ToLocal(s.a);var b=blade.ToLocal(s.b);
                    if((a[v]>mid)==(b[v]>mid))continue;
                    crosses.Add((Mathf.LerpUnclamped(a[u],b[u],(mid-a[v])/(b[v]-a[v])),s));
                }
                crosses.Sort((a,b)=>a.x.CompareTo(b.x));
                // Remove coincident intersections in pairs (shared source triangle edges).
                for(int k=crosses.Count-2;k>=0;k--)if(Mathf.Abs(crosses[k].x-crosses[k+1].x)<Epsilon){crosses.RemoveAt(k+1);crosses.RemoveAt(k);k--;}
                if((crosses.Count&1)!=0)return false;
                float X(Segment s,float y){var a=blade.ToLocal(s.a);var b=blade.ToLocal(s.b);return Mathf.LerpUnclamped(a[u],b[u],(y-a[v])/(b[v]-a[v]));}
                TissueVertex Vertex(float px,float py){var p=Vector3.zero;p[axis]=sign*blade.extents[axis];p[u]=px;p[v]=py;var lp=matrix.inverse.MultiplyPoint3x4(blade.ToWorld(p));return new TissueVertex{position=lp,rest=lp,normal=ln,uv=new Vector2(px,py)*30,tangent=new Vector4(1,0,0,1)};}
                for(int k=0;k+1<crosses.Count;k+=2)
                {
                    var p=new List<TissueVertex>{Vertex(X(crosses[k].s,y0),y0),Vertex(X(crosses[k+1].s,y0),y0),Vertex(X(crosses[k+1].s,y1),y1),Vertex(X(crosses[k].s,y1),y1)};
                    if(Vector3.Dot(Vector3.Cross(p[1].position-p[0].position,p[2].position-p[0].position),ln)<0)p.Reverse();
                    AddPolygon(output,p,material,island);
                }
            }
            return true;
        }
    }
}
