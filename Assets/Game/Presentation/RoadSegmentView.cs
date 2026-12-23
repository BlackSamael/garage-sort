using UnityEngine;

namespace GarageSort.Presentation
{
    /// <summary>Renders one authored directed road segment with an arrow marker.</summary>
    public sealed class RoadSegmentView : MonoBehaviour
    {
        private Material _material;

        public int SegmentId { get; private set; }
        public Vector2 VisualStart { get; private set; }
        public Vector2 VisualEnd { get; private set; }

        public void Initialize(int segmentId, Vector2 start, Vector2 end, bool blocked, Material material)
        {
            SegmentId = segmentId;
            _material = material;
            var direction = (end - start).normalized;
            var perpendicular = new Vector2(-direction.y, direction.x);
            var offset = (Mathf.Abs(end.x - start.x) < 0.05f || Mathf.Abs(end.y - start.y) < 0.05f)
                ? 0f : ((segmentId & 1) == 0 ? 0.055f : -0.055f);
            var color = blocked ? new Color(0.92f, 0.27f, 0.24f) : new Color(0.48f, 0.56f, 0.64f);
            var adjustedStart = start + perpendicular * offset;
            var adjustedEnd = end + perpendicular * offset;
            VisualStart = adjustedStart;
            VisualEnd = adjustedEnd;

            CreateLine("Directed road", adjustedStart, adjustedEnd, blocked ? 0.13f : 0.085f, color, 2);
            var arrowTip = Vector2.Lerp(adjustedStart, adjustedEnd, 0.72f);
            var arrowBase = arrowTip - direction * 0.24f;
            CreateLine("Arrow left", arrowTip, arrowBase + perpendicular * 0.15f,
                blocked ? 0.085f : 0.065f, color, 3);
            CreateLine("Arrow right", arrowTip, arrowBase - perpendicular * 0.15f,
                blocked ? 0.085f : 0.065f, color, 3);
        }

        private LineRenderer CreateLine(string objectName, Vector2 start, Vector2 end,
            float width, Color color, int sortingOrder)
        {
            var lineObject = new GameObject(objectName);
            lineObject.transform.SetParent(transform, false);
            var line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.startWidth = width;
            line.endWidth = width;
            line.startColor = color;
            line.endColor = color;
            line.material = _material;
            line.numCapVertices = 3;
            line.sortingOrder = sortingOrder;
            return line;
        }
    }
}
