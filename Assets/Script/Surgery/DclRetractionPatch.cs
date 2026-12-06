using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>A local connected patch; follows mesh edges and preserves the cutter's tissue islands.</summary>
    internal sealed class DclRetractionPatch
    {
        public readonly TissueGeometry geometry;
        public readonly int[] indices;
        public readonly float[] weights;
        public readonly Vector3 restPoint;
        public readonly int anchor;

        DclRetractionPatch(TissueGeometry geometry, int[] indices, float[] weights, int anchor)
        {
            this.geometry = geometry; this.indices = indices; this.weights = weights; this.anchor = anchor;
            restPoint = geometry.vertices[anchor].rest;
        }

        public static DclRetractionPatch Create(TissueGeometry geometry, Transform frame, Vector3 worldPoint, float radius, Func<Vector3, float> pin = null)
        {
            if (geometry == null || geometry.triangles.Count == 0) return null;
            int seed = -1, island = 0; float best = float.PositiveInfinity;
            foreach (var triangle in geometry.triangles)
            {
                Find(triangle.a, triangle.island); Find(triangle.b, triangle.island); Find(triangle.c, triangle.island);
            }
            void Find(int index, int tissueIsland)
            {
                float distance = (frame.TransformPoint(geometry.vertices[index].position) - worldPoint).sqrMagnitude;
                if (distance < best) { best = distance; seed = index; island = tissueIsland; }
            }
            if (seed < 0 || best > radius * radius) return null;
            Vector3 origin = geometry.vertices[seed].position;
            var neighbors = new Dictionary<int, List<int>>();
            var weld = new Dictionary<TissueGeometry.PointKey, List<int>>();
            float radiusSquared = radius * radius;
            bool Near(int index) => frame.TransformVector(geometry.vertices[index].position - origin).sqrMagnitude <= radiusSquared;
            void Add(int index)
            {
                if (neighbors.ContainsKey(index)) return;
                neighbors[index] = new List<int>(8);
                var key = new TissueGeometry.PointKey(geometry.vertices[index].position, 1e-7f);
                if (!weld.TryGetValue(key, out var coincident)) weld.Add(key, coincident = new List<int>(2));
                coincident.Add(index);
            }
            void Edge(int a, int b)
            {
                if (!Near(a) || !Near(b)) return;
                Add(a); Add(b); neighbors[a].Add(b); neighbors[b].Add(a);
            }
            foreach (var triangle in geometry.triangles)
            {
                if (triangle.island != island) continue;
                Edge(triangle.a, triangle.b); Edge(triangle.b, triangle.c); Edge(triangle.c, triangle.a);
            }
            // Coincident render seams are joined only within the same current tissue island.
            foreach (var group in weld.Values)
                for (int i = 1; i < group.Count; i++) { neighbors[group[0]].Add(group[i]); neighbors[group[i]].Add(group[0]); }
            if (!neighbors.ContainsKey(seed)) return null;
            var distanceTo = new Dictionary<int, float> { [seed] = 0 };
            var queue = new Queue<int>(); queue.Enqueue(seed);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (int next in neighbors[current])
                {
                    float distance = distanceTo[current] + frame.TransformVector(geometry.vertices[next].position - geometry.vertices[current].position).magnitude;
                    if (distance >= radius || distanceTo.TryGetValue(next, out float known) && known <= distance + 1e-7f) continue;
                    distanceTo[next] = distance; queue.Enqueue(next);
                }
            }
            var ids = new int[distanceTo.Count]; var weights = new float[ids.Length]; int cursor = 0;
            foreach (var pair in distanceTo)
            {
                float t = 1 - pair.Value / radius;
                ids[cursor] = pair.Key;
                weights[cursor++] = t * t * (3 - 2 * t) * (pin == null ? 1 : Mathf.Clamp01(pin(geometry.vertices[pair.Key].rest)));
            }
            return new DclRetractionPatch(geometry, ids, weights, seed);
        }
    }
}
