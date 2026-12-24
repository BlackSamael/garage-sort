using System.Collections.Generic;
using UnityEngine;

namespace GarageSort.Presentation
{
    /// <summary>Opaque capsule unions drawn in two passes, sharing the movement endpoints.</summary>
    public sealed class RoadNetworkView : MonoBehaviour
    {
        private readonly List<Vector2> _starts = new List<Vector2>();
        private readonly List<Vector2> _ends = new List<Vector2>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private Material _material;
        private float _radius;

        internal void Add(Vector2 start, Vector2 end)
        {
            for (int i = 0; i < _starts.Count; i++)
                if ((_starts[i] == start && _ends[i] == end) ||
                    (_starts[i] == end && _ends[i] == start)) return;
            _starts.Add(start);
            _ends.Add(end);
        }

        internal void Build(VisualArt art)
        {
            _radius = art.Theme.RoadWidth / 2;
            _material = new Material(Shader.Find("Sprites/Default"));
            Draw("Road border", _radius + art.Theme.BorderWidth, art.Theme.RoadBorder, 1);
            Draw("Road surface", _radius, art.Theme.Road, 2);
        }

        public bool Contains(Vector2 point)
        {
            for (int i = 0; i < _starts.Count; i++)
            {
                var direction = _ends[i] - _starts[i];
                float t = direction.sqrMagnitude > 0 ?
                    Mathf.Clamp01(Vector2.Dot(point - _starts[i], direction) / direction.sqrMagnitude) : 0;
                if (Vector2.Distance(point, _starts[i] + direction * t) <= _radius) return true;
            }
            return false;
        }

        private void Draw(string objectName, float radius, Color color, int order)
        {
            const int arcSteps = 24;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int segment = 0; segment < _starts.Count; segment++)
            {
                int center = vertices.Count;
                vertices.Add((_starts[segment] + _ends[segment]) / 2);
                var delta = _ends[segment] - _starts[segment];
                float angle = Mathf.Atan2(delta.y, delta.x);
                for (int end = 0; end < 2; end++)
                {
                    var position = end == 0 ? _starts[segment] : _ends[segment];
                    float startAngle = angle + (end == 0 ? Mathf.PI / 2 : -Mathf.PI / 2);
                    for (int step = 0; step <= arcSteps; step++)
                    {
                        float a = startAngle + Mathf.PI * step / arcSteps;
                        vertices.Add(position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                    }
                }
                int ringCount = 2 * (arcSteps + 1);
                for (int i = 0; i < ringCount; i++)
                {
                    triangles.Add(center);
                    triangles.Add(center + 1 + i);
                    triangles.Add(center + 1 + (i + 1) % ringCount);
                }
            }
            var mesh = new Mesh { name = objectName };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var colors = new Color[vertices.Count];
            color.a = 1; // Opaque overlaps keep physical junctions free of alpha seams.
            for (int i = 0; i < colors.Length; i++) colors[i] = color;
            mesh.colors = colors;
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var surface = new GameObject(objectName, typeof(MeshFilter), typeof(MeshRenderer));
            surface.transform.SetParent(transform, false);
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = order;
        }

        private void OnDestroy()
        {
            foreach (var mesh in _meshes) Destroy(mesh);
            if (_material) Destroy(_material);
        }
    }
}
