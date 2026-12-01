using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    public struct TissueVertex
    {
        public Vector3 position, rest, normal;
        public Vector2 uv;
        public Vector4 tangent;
        public static TissueVertex Lerp(TissueVertex a, TissueVertex b, float t) => new TissueVertex
        {
            position = Vector3.LerpUnclamped(a.position, b.position, t), rest = Vector3.LerpUnclamped(a.rest, b.rest, t),
            normal = Vector3.LerpUnclamped(a.normal, b.normal, t).normalized,
            uv = Vector2.LerpUnclamped(a.uv, b.uv, t), tangent = Vector4.LerpUnclamped(a.tangent, b.tangent, t)
        };
    }
    public struct TissueTriangle
    {
        public int a, b, c, material, island;
        public TissueTriangle(int a, int b, int c, int material, int island = 0)
        { this.a = a; this.b = b; this.c = c; this.material = material; this.island = island; }
    }
    public sealed class TissueGeometry
    {
        public readonly List<TissueVertex> vertices = new List<TissueVertex>();
        public readonly List<TissueTriangle> triangles = new List<TissueTriangle>();
        public int materialCount;
        public bool closed;

        public static TissueGeometry Read(Mesh mesh, bool analyze = true)
        {
            if (!mesh.isReadable) throw new InvalidOperationException(mesh.name + " needs Read/Write enabled (Tools/Surgery/Prepare MainScene).");
            var g = new TissueGeometry { materialCount = mesh.subMeshCount };
            var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var tangents = mesh.tangents;
            for (int i = 0; i < p.Length; i++) g.vertices.Add(new TissueVertex { position = p[i], rest = p[i], normal = n.Length == p.Length ? n[i] : Vector3.up, uv = uv.Length == p.Length ? uv[i] : Vector2.zero, tangent = tangents.Length == p.Length ? tangents[i] : new Vector4(1, 0, 0, 1) });
            for (int m = 0; m < mesh.subMeshCount; m++)
            {
                if (mesh.GetTopology(m) != MeshTopology.Triangles) continue;
                var indices = mesh.GetTriangles(m);
                for (int i = 0; i < indices.Length; i += 3) g.triangles.Add(new TissueTriangle(indices[i], indices[i + 1], indices[i + 2], m));
            }
            float tolerance=Mathf.Max(0.000000001f,mesh.bounds.size.magnitude*0.000001f);
            if(analyze)g.AnalyzeTopology(tolerance);
            return g;
        }
        public void AnalyzeTopology(float tolerance)
        {
            var components = Components(tolerance);
            for (int c = 0; c < components.Count; c++) foreach (int i in components[c]) { var t = triangles[i]; t.island = c; triangles[i] = t; }
            closed = IsClosed(tolerance);
        }
        public void Upload(Mesh mesh)
        {
            var p = new Vector3[vertices.Count]; var n = new Vector3[p.Length]; var u = new Vector2[p.Length]; var tangents = new Vector4[p.Length];
            for (int i = 0; i < p.Length; i++) { var v = vertices[i]; p[i] = v.position; n[i] = v.normal; u[i] = v.uv; tangents[i] = v.tangent; }
            mesh.Clear(); mesh.indexFormat = p.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = p; mesh.normals = n; mesh.uv = u; mesh.tangents = tangents;
            mesh.subMeshCount = materialCount;
            var lists = new List<int>[materialCount]; for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
            foreach (var t in triangles) { lists[t.material].Add(t.a); lists[t.material].Add(t.b); lists[t.material].Add(t.c); }
            for (int m = 0; m < lists.Length; m++) mesh.SetTriangles(lists[m], m, false);
            mesh.RecalculateBounds();
        }
        public TissueGeometry Extract(List<int> selection)
        {
            var g = new TissueGeometry { materialCount = materialCount, closed = closed };
            var map = new Dictionary<int, int>();
            int Map(int i) { if (!map.TryGetValue(i, out int v)) { v = g.vertices.Count; g.vertices.Add(vertices[i]); map.Add(i, v); } return v; }
            foreach (var i in selection) { var t = triangles[i]; g.triangles.Add(new TissueTriangle(Map(t.a), Map(t.b), Map(t.c), t.material, t.island)); }
            return g;
        }
        public TissueGeometry Compact()
        {
            var result=new TissueGeometry{materialCount=materialCount,closed=closed};
            const float tolerance=0.0000001f;
            var map=new Dictionary<(PointKey position,int material,int island),List<int>>();
            int Map(int index,int material,int island)
            {
                var vertex=vertices[index];var key=(new PointKey(vertex.position,tolerance),material,island);
                if(!map.TryGetValue(key,out var bucket)){bucket=new List<int>();map.Add(key,bucket);}
                foreach(int mapped in bucket)
                {
                    var other=result.vertices[mapped];
                    // Merge only numerical duplicates. Preserve UV/normal/tangent seams,
                    // spring rest poses, material boundaries and separate tissue islands.
                    if((vertex.position-other.position).sqrMagnitude<=tolerance*tolerance&&(vertex.rest-other.rest).sqrMagnitude<=tolerance*tolerance
                        &&(vertex.normal-other.normal).sqrMagnitude<1e-8f&&(vertex.uv-other.uv).sqrMagnitude<1e-12f&&(vertex.tangent-other.tangent).sqrMagnitude<1e-8f)return mapped;
                }
                int added=result.vertices.Count;result.vertices.Add(vertex);bucket.Add(added);return added;
            }
            foreach(var t in triangles)
                result.triangles.Add(new TissueTriangle(Map(t.a,t.material,t.island),Map(t.b,t.material,t.island),Map(t.c,t.material,t.island),t.material,t.island));
            return result;
        }
        public float Area(List<int> selection)
        {
            float area = 0;
            foreach (int i in selection) { var t = triangles[i]; area += Vector3.Cross(vertices[t.b].position - vertices[t.a].position, vertices[t.c].position - vertices[t.a].position).magnitude * 0.5f; }
            return area;
        }
        public readonly struct PointKey : IEquatable<PointKey>
        {
            readonly long x, y, z;
            public PointKey(Vector3 p, float tolerance) { x = (long)Math.Round(p.x / tolerance); y = (long)Math.Round(p.y / tolerance); z = (long)Math.Round(p.z / tolerance); }
            public bool Equals(PointKey o) => x == o.x && y == o.y && z == o.z;
            public override bool Equals(object o) => o is PointKey k && Equals(k);
            public override int GetHashCode() { unchecked { return (x.GetHashCode() * 397 ^ y.GetHashCode()) * 397 ^ z.GetHashCode(); } }
        }
        public List<List<int>> Components(float tolerance)
        {
            var parent = new int[triangles.Count]; for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Root(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            var owners = new Dictionary<(PointKey, int), int>();
            void Join(int vertex, int triangle, int island)
            {
                var key = (new PointKey(vertices[vertex].position, tolerance), island);
                if (owners.TryGetValue(key, out int other)) parent[Root(triangle)] = Root(other); else owners.Add(key, triangle);
            }
            for (int i = 0; i < triangles.Count; i++)
            {
                var t = triangles[i];
                Join(t.a,i,t.island); Join(t.b,i,t.island); Join(t.c,i,t.island);
            }
            var result = new Dictionary<int, List<int>>();
            for (int i = 0; i < parent.Length; i++) { int r = Root(i); if (!result.TryGetValue(r, out var list)) result[r] = list = new List<int>(); list.Add(i); }
            return new List<List<int>>(result.Values);
        }
        bool IsClosed(float tolerance)
        {
            var weld = new Dictionary<PointKey, int>(); var ids = new int[vertices.Count];
            for (int i = 0; i < ids.Length; i++) { var k = new PointKey(vertices[i].position, tolerance); if (!weld.TryGetValue(k, out int v)) weld.Add(k, v = weld.Count); ids[i] = v; }
            var edges = new Dictionary<(int, int), int>();
            void Edge(int a, int b) { if(a==b)return; var k=a<b?(a,b):(b,a);edges.TryGetValue(k,out int count);edges[k]=count+1; }
            foreach (var t in triangles)
            {
                Edge(ids[t.a],ids[t.b]);Edge(ids[t.b],ids[t.c]);Edge(ids[t.c],ids[t.a]);
            }
            foreach (var edge in edges) if (edge.Value != 2) return false;
            return edges.Count > 0;
        }
    }
}
