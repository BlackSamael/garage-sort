using UnityEngine;

namespace GarageSort.Presentation
{
    /// <summary>Displays the current open/closed state of one configured Traffic Gate.</summary>
    public sealed class TrafficGateView : MonoBehaviour
    {
        private LineRenderer _barrier;
        private TextMesh _label;

        public int GateId { get; private set; }
        public bool IsOpen { get; private set; }

        public void Initialize(int gateId, Vector2 from, Vector2 to, Material material)
        {
            GateId = gateId;
            var direction = (to - from).normalized;
            var midpoint = Vector2.Lerp(from, to, 0.5f);
            var perpendicular = new Vector2(-direction.y, direction.x);

            _barrier = gameObject.AddComponent<LineRenderer>();
            _barrier.useWorldSpace = true;
            _barrier.positionCount = 2;
            _barrier.SetPosition(0, midpoint - perpendicular * 0.36f);
            _barrier.SetPosition(1, midpoint + perpendicular * 0.36f);
            _barrier.startWidth = 0.22f;
            _barrier.endWidth = 0.22f;
            _barrier.material = material;
            _barrier.sortingOrder = 12;

            var labelObject = new GameObject("Traffic Gate label");
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.position = midpoint + Vector2.up * 0.48f;
            _label = labelObject.AddComponent<TextMesh>();
            _label.fontSize = 28;
            _label.characterSize = 0.10f;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.GetComponent<MeshRenderer>().sortingOrder = 14;
            SetOpen(false);
        }

        public void SetOpen(bool isOpen)
        {
            IsOpen = isOpen;
            _barrier.enabled = !isOpen;
            var color = isOpen ? new Color(0.28f, 0.88f, 0.51f) : new Color(0.96f, 0.28f, 0.23f);
            _barrier.startColor = color;
            _barrier.endColor = color;
            _label.color = color;
            _label.text = "GATE " + GateId + (isOpen ? " OPEN" : " CLOSED");
        }
    }
}
