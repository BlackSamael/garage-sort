using UnityEngine;

namespace GarageSort.Presentation
{
    public sealed class TrafficGateView : MonoBehaviour
    {
        private Transform _arm;
        private TextMesh _label;
        private int _unlock;
        public Quaternion BarrierRotation => _arm.localRotation;
        public int GateId { get; private set; }
        public bool IsOpen { get; private set; }

        internal void Initialize(int id, Vector2 from, Vector2 to, int unlock, VisualArt art)
        {
            GateId = id;
            _unlock = unlock;
            transform.position = Vector2.Lerp(from, to, 0.08f);
            transform.up = to-from;
            float length = art.Theme.RoadWidth+0.45f;
            var shadow = art.Shape(transform, "Base shadow", Vector2.one * 0.62f,
                new Color(0, 0, 0, art.Theme.ShadowOpacity), 30, 0.2f);
            shadow.transform.localPosition = Vector2.right * length / 2 + art.Theme.ShadowOffset;
            var stand = art.Shape(transform,"Base",Vector2.one*0.52f,
                art.Theme.GateBase ? Color.white : art.Theme.PrimaryText,32,0.14f,art.Base);
            stand.transform.localPosition = Vector2.right*length/2;
            _arm = new GameObject("Hinge").transform;
            _arm.SetParent(transform,false);
            _arm.localPosition = stand.transform.localPosition;
            var arm = art.Shape(_arm,"Barrier",new Vector2(length,0.31f),Color.white,31,sprite:art.Arm);
            arm.transform.localPosition = Vector2.left*length/2;
            _label = art.Label(transform,art.Theme.GateCaptionOffset,0.44f,33);
        }

        public void SetOpen(bool isOpen)
        {
            IsOpen = isOpen;
            _arm.localRotation = Quaternion.Euler(0,0,isOpen ? -90 : 0);
            _label.text = "GATE " + _unlock + "\n" + (isOpen ? "OPEN" : "Complete " + _unlock);
        }
    }
}
