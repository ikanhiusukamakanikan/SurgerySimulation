using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>One reusable world-space mesh for all marks; no transparent quads or renderer feature required.</summary>
    internal sealed class BloodSurfaceMarks : IDisposable
    {
        const int Sides = 20;
        const int VerticesPerMark = Sides+1;
        const float SurfaceOffset = 0.00025f;
        sealed class Mark
        {
            public Transform anchor;
            public Collider collider;
            public Vector3 localPoint, localNormal;
            public readonly Vector3[] points = new Vector3[VerticesPerMark];
            public readonly Vector3[] normals = new Vector3[VerticesPerMark];
            public float radius, expires, lifetime, angle;
            public Color color;
        }
        readonly Mark[] marks;
        readonly Mesh mesh;
        readonly Vector3[] vertices, normals;
        readonly Color[] colors;
        readonly Vector2[] uv;
        readonly int[] triangles;
        public int ActiveCount { get; private set; }

        public BloodSurfaceMarks(Transform parent, Material material, int capacity)
        {
            marks = new Mark[capacity]; for (int i = 0; i < capacity; i++) marks[i] = new Mark();
            vertices = new Vector3[capacity*VerticesPerMark]; normals = new Vector3[vertices.Length]; colors = new Color[vertices.Length];
            uv = new Vector2[vertices.Length]; triangles = new int[capacity*Sides*3];
            for (int m = 0; m < capacity; m++)
            {
                int start = m*VerticesPerMark; uv[start] = Vector2.one*0.5f;
                for (int s = 0; s < Sides; s++)
                {
                    float angle = s*Mathf.PI*2/Sides;
                    uv[start+s+1] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))*0.5f+Vector2.one*0.5f;
                    int index = (m*Sides+s)*3;
                    triangles[index] = start; triangles[index+1] = start+s+1; triangles[index+2] = start+(s+1)%Sides+1;
                }
            }
            mesh = new Mesh { name = "Pooled blood surface marks" }; mesh.MarkDynamic();
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            var go = new GameObject("Blood surface marks (batched)"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
        }

        public void Add(Transform anchor, Collider collider, Vector3 point, Vector3 normal, Color color, float radius, float maximumRadius, float lifetime)
        {
            if (!anchor || normal.sqrMagnitude < 0.1f) return;
            normal.Normalize(); maximumRadius = Mathf.Max(0.001f, maximumRadius); radius = Mathf.Clamp(radius, 0.001f, maximumRadius);
            Mark selected = null;
            foreach (var mark in marks)
            {
                if (!mark.anchor || mark.expires <= Time.time) continue;
                var worldPoint = mark.anchor.TransformPoint(mark.localPoint);
                var worldNormal = mark.anchor.worldToLocalMatrix.transpose.MultiplyVector(mark.localNormal).normalized;
                if (mark.anchor == anchor && (worldPoint-point).sqrMagnitude < Mathf.Pow(Mathf.Max(0.006f, mark.radius), 2) && Vector3.Dot(normal, worldNormal) > 0.85f)
                {
                    selected = mark;
                    // Add area conservatively and keep vertical surface marks smaller.
                    float limit = maximumRadius*Mathf.Lerp(0.6f, 1, Mathf.Abs(Vector3.Dot(normal, Vector3.up)));
                    mark.radius = Mathf.Min(limit, Mathf.Sqrt(mark.radius*mark.radius+radius*radius*0.35f));
                    point = worldPoint; normal = worldNormal; break;
                }
            }
            if (selected == null)
            {
                foreach (var mark in marks) if (!mark.anchor || mark.expires <= Time.time) { selected = mark; break; }
                if (selected == null)
                {
                    selected = marks[0]; foreach (var mark in marks) if (mark.expires < selected.expires) selected = mark;
                }
                selected.radius = radius; selected.angle = UnityEngine.Random.Range(0, Mathf.PI*2);
            }
            selected.anchor = anchor; selected.collider = collider;
            selected.localPoint = anchor.InverseTransformPoint(point);
            selected.localNormal = anchor.localToWorldMatrix.transpose.MultiplyVector(normal).normalized;
            selected.color = color; selected.lifetime = Mathf.Max(5, lifetime); selected.expires = Time.time+selected.lifetime;
            Conform(selected, point, normal);
        }
        static void Conform(Mark mark, Vector3 point, Vector3 normal)
        {
            var tangent = Vector3.Cross(Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right, normal).normalized;
            var bitangent = Vector3.Cross(normal, tangent);
            for (int i = 0; i < VerticesPerMark; i++)
            {
                float angle = (i-1)*Mathf.PI*2/Sides+mark.angle;
                var position = point + (i == 0 ? Vector3.zero : (tangent*Mathf.Cos(angle)+bitangent*Mathf.Sin(angle))*mark.radius);
                var surfaceNormal = normal;
                // Project only onto the receiving collider so marks cannot jump across nearby anatomy.
                float reach = Mathf.Max(0.004f, mark.radius);
                if (mark.collider && mark.collider.enabled && mark.collider.Raycast(new Ray(position+normal*reach, -normal), out var hit, reach*2) && Vector3.Dot(hit.normal, normal) > 0.25f)
                { position = hit.point; surfaceNormal = hit.normal; }
                mark.points[i] = mark.anchor.InverseTransformPoint(position+surfaceNormal*SurfaceOffset);
                mark.normals[i] = mark.anchor.localToWorldMatrix.transpose.MultiplyVector(surfaceNormal).normalized;
            }
        }
        public void Tick(float time)
        {
            ActiveCount = 0; bool hasBounds = false; var bounds = new Bounds();
            for (int m = 0; m < marks.Length; m++)
            {
                var mark = marks[m]; bool active = mark.anchor && mark.anchor.gameObject.activeInHierarchy && mark.expires > time;
                if (active) ActiveCount++;
                var matrix = active ? mark.anchor.localToWorldMatrix : Matrix4x4.identity;
                var normalMatrix = active ? matrix.inverse.transpose : Matrix4x4.identity;
                var color = mark.color; color.a = active ? Mathf.Clamp01((mark.expires-time)/5) : 0;
                for (int v = 0; v < VerticesPerMark; v++)
                {
                    int index = m*VerticesPerMark+v;
                    vertices[index] = active ? matrix.MultiplyPoint3x4(mark.points[v]) : Vector3.zero;
                    normals[index] = active ? normalMatrix.MultiplyVector(mark.normals[v]).normalized : Vector3.up; colors[index] = color;
                    if (active) { if (!hasBounds) { bounds = new Bounds(vertices[index], Vector3.one*0.01f); hasBounds = true; } else bounds.Encapsulate(vertices[index]); }
                }
            }
            mesh.vertices = vertices; mesh.normals = normals; mesh.colors = colors; bounds.Expand(0.01f); mesh.bounds = bounds;
        }
        public void Clear() { foreach (var mark in marks) { mark.anchor = null; mark.expires = 0; } Tick(Time.time); }
        public void Dispose() { if (mesh) UnityEngine.Object.Destroy(mesh); }
    }
}
