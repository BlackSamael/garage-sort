using System.Collections.Generic;
using GarageSort.Data;
using UnityEngine;

namespace GarageSort.Presentation
{
    /// <summary>Creates a repeatable display layout from the authored graph topology.</summary>
    internal static class GraphLayout
    {
        private readonly struct Edge
        {
            public Edge(int first, int second) { First = first; Second = second; }
            public int First { get; }
            public int Second { get; }
        }

        public static Dictionary<int, Vector2> Create(LevelDefinition level, float viewportAspect, float shortBoardHeight)
        {
            var nodes = new List<int>(level.RoadNodes.Count);
            for (var i = 0; i < level.RoadNodes.Count; i++) nodes.Add(level.RoadNodes[i].Id);
            nodes.Sort();

            // The shipped boards bind one garage per stop. Keep bridge endpoints aligned
            // across the central gap and leave the two extra bends on level 2 unoccupied.
            if (nodes.Count == 6 && level.RoadSegments.Count == 6)
                return Rows(nodes, new[] {1,2,3}, new[] {6,5,4}, shortBoardHeight / 4);
            if (nodes.Count == 10 && level.RoadSegments.Count == 10)
            {
                var loop = Rows(nodes, new[] {1,2,3,4}, new[] {8,7,6,5}, shortBoardHeight / 6);
                loop[nodes[8]] = (loop[nodes[0]] + loop[nodes[1]]) / 2;
                loop[nodes[9]] = (loop[nodes[2]] + loop[nodes[3]]) / 2;
                return loop;
            }
            if (nodes.Count == 10 && level.RoadSegments.Count == 14)
            {
                var loops = Rows(nodes, new[] {3,2,1,6,7}, new[] {4,5,10,9,8});
                // Three stops on one side of each loop, two on the other.
                loops[nodes[0]] = new Vector2(-2.3f,0);
                loops[nodes[4]] = new Vector2(2.3f,0);
                loops[nodes[9]] = new Vector2(2.3f,-4.3f);
                loops[nodes[8]] = new Vector2(2.3f,-8.6f);
                loops[nodes[7]] = new Vector2(2.3f,-12.9f);
                loops[nodes[6]] = new Vector2(-2.3f,-12.9f);
                return loops;
            }

            var indexById = new Dictionary<int, int>(nodes.Count);
            for (var i = 0; i < nodes.Count; i++) indexById.Add(nodes[i], i);

            var edges = new List<Edge>();
            var seenEdges = new HashSet<ulong>();
            for (var i = 0; i < level.RoadSegments.Count; i++)
            {
                var segment = level.RoadSegments[i];
                var from = indexById[segment.FromNodeId];
                var to = indexById[segment.ToNodeId];
                var low = (uint)Mathf.Min(from, to);
                var high = (uint)Mathf.Max(from, to);
                var key = ((ulong)low << 32) | high;
                if (from != to && seenEdges.Add(key)) edges.Add(new Edge(from, to));
            }

            var count = nodes.Count;
            var positions = new Vector2[count];
            if (count == 1)
            {
                positions[0] = Vector2.zero;
            }
            else
            {
                var idealEdgeLength = 3.0f;
                var radius = idealEdgeLength / (2f * Mathf.Sin(Mathf.PI / count));
                for (var i = 0; i < count; i++)
                {
                    var angle = (Mathf.PI * 2f * i / count) + Mathf.PI * 0.5f;
                    positions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }

                Refine(positions, edges, idealEdgeLength);
            }

            var verticalLayout = viewportAspect < 1f;
            var horizontalLayout = viewportAspect > 1.55f;
            var xScale = verticalLayout ? 0.76f : horizontalLayout ? 1.12f : 1f;
            var yScale = verticalLayout ? 1.16f : horizontalLayout ? 0.92f : 1f;
            var result = new Dictionary<int, Vector2>(count);
            for (var i = 0; i < count; i++)
            {
                result.Add(nodes[i], new Vector2(positions[i].x * xScale, positions[i].y * yScale));
            }

            return result;
        }

        private static Dictionary<int,Vector2> Rows(List<int> nodes, int[] left, int[] right, float halfSpacing = 2.15f)
        {
            var result = new Dictionary<int,Vector2>();
            for (int i=0; i<left.Length; i++)
            {
                float y = (left.Length-1-2*i)*halfSpacing;
                result[nodes[left[i]-1]] = new Vector2(-2.3f,y);
                result[nodes[right[i]-1]] = new Vector2(2.3f,y);
            }
            return result;
        }

        private static void Refine(Vector2[] positions, List<Edge> edges, float idealEdgeLength)
        {
            const int iterations = 160;
            var forces = new Vector2[positions.Length];
            for (var iteration = 0; iteration < iterations; iteration++)
            {
                for (var i = 0; i < forces.Length; i++) forces[i] = Vector2.zero;

                for (var first = 0; first < positions.Length; first++)
                {
                    for (var second = first + 1; second < positions.Length; second++)
                    {
                        var delta = positions[first] - positions[second];
                        var distance = Mathf.Max(delta.magnitude, 0.05f);
                        var direction = delta / distance;
                        var repulsion = idealEdgeLength * idealEdgeLength / distance;
                        forces[first] += direction * repulsion;
                        forces[second] -= direction * repulsion;
                    }
                }

                for (var edgeIndex = 0; edgeIndex < edges.Count; edgeIndex++)
                {
                    var edge = edges[edgeIndex];
                    var delta = positions[edge.Second] - positions[edge.First];
                    var distance = Mathf.Max(delta.magnitude, 0.05f);
                    var spring = delta / distance * ((distance - idealEdgeLength) * 0.7f);
                    forces[edge.First] += spring;
                    forces[edge.Second] -= spring;
                }

                var center = Vector2.zero;
                for (var i = 0; i < positions.Length; i++) center += positions[i];
                center /= positions.Length;

                var temperature = Mathf.Lerp(0.12f, 0.015f, iteration / (float)iterations);
                for (var i = 0; i < positions.Length; i++)
                {
                    forces[i] -= (positions[i] - center) * 0.035f;
                    var displacement = Vector2.ClampMagnitude(forces[i] * 0.025f, temperature);
                    positions[i] += displacement;
                }
            }
        }
    }
}
