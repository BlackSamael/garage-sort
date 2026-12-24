using System;
using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Presentation
{
    public sealed class GarageView : MonoBehaviour
    {
        internal const float Length = 6f;
        private static readonly Vector2 Size = new Vector2(2.4f, Length);
        private SpriteRenderer _border, _body, _highlight;
        private Transform[] _slots;
        private SpriteRenderer[] _slotMarks;
        private SpriteRenderer _opening;
        private TextMesh _label;
        private GameObject _check, _exit;
        private GarageSortVisualTheme _theme;
        private float _scale;

        public int GarageId { get; private set; }
        public int SlotCount => _slots.Length;
        public Collider2D HitTarget { get; private set; }
        public bool IsCompleted => _check.activeSelf;
        public Color BorderColor => _border.color;
        public Color BackgroundColor => _body.color;
        public Vector2 ExitPoint => transform.TransformPoint(Vector2.up * (Length / 2));

        internal void Initialize(int garageId, int capacity, Vector2 position, Vector2 exit, VisualArt art)
        {
            GarageId = garageId;
            transform.position = position;
            transform.up = exit;
            var t = _theme = art.Theme;
            var collider = gameObject.AddComponent<BoxCollider2D>();
            collider.size = Size;
            HitTarget = collider;
            var shadow = art.Shape(transform,"Shadow",Size,new Color(0,0,0,t.ShadowOpacity*0.6f),6,t.CornerRadius);
            shadow.transform.position += Vector3.down*0.12f;
            _highlight = art.Shape(transform,"Highlight",Size+Vector2.one*2*t.HighlightThickness,t.Selected,7,t.CornerRadius+t.HighlightThickness);
            _border = art.Shape(transform,"Border",Size,t.GarageBorder,8,t.CornerRadius);
            float outline = Mathf.Min(t.Outline,0.25f);
            _body = art.Shape(transform,"Interior",Size-Vector2.one*2*outline,t.Empty,9,t.CornerRadius-outline);
            float inset = outline + Mathf.Min(t.Padding,0.42f);
            float pitch = (Length-2*inset)/capacity;
            float height = pitch-Mathf.Min(pitch*0.25f,t.SlotSpacing);
            float width = Mathf.Min(Size.x-2*inset,height*0.85f);
            _scale = Mathf.Min(width/t.CarSize.x,height/t.CarSize.y)*t.CarScale;
            _slots = new Transform[capacity];
            _slotMarks = new SpriteRenderer[capacity];
            for (int i=0; i<capacity; i++)
            {
                var slot = new GameObject("Slot " + i).transform;
                slot.SetParent(transform, false);
                slot.localPosition = Vector2.up * (Length / 2 - inset - (i + 0.5f) * pitch);
                _slots[i] = slot;
                // A single quiet parking stop replaces the nested inventory-style rectangles.
                var mark = art.Shape(transform, "Parking stop " + i,
                    new Vector2(width * 0.65f, 0.055f), t.GarageBorder, 11, 0.025f);
                mark.transform.localPosition = slot.localPosition + Vector3.down * height * 0.43f;
                _slotMarks[i] = mark;
            }

            // Cover the road-facing wall to leave a visible bay opening.
            _opening = art.Shape(transform, "Opening", new Vector2(Size.x * 0.7f, outline * 3f),
                t.Empty, 12, 0.02f);
            _opening.transform.localPosition = Vector2.up * (Length / 2 - outline / 2);
            _label = art.Label(transform,Vector2.up*1.68f,0.56f,15);
            _exit = new GameObject("Exit arrow");
            _exit.transform.SetParent(transform,false);
            _exit.transform.localPosition = Vector2.up*(Length/2+0.43f);
            for (int sign=-1; sign<=1; sign+=2)
                art.Stroke(_exit.transform,new Vector2(sign*0.26f,-0.12f),Vector2.up*0.14f,0.13f,t.Marking,16);
            _check = new GameObject("Completed");
            _check.transform.SetParent(transform,false);
            _check.transform.localPosition = _exit.transform.localPosition;
            _check.transform.rotation = Quaternion.identity;
            art.Shape(_check.transform,"Badge",Vector2.one*0.92f,t.Completed,13,0.46f);
            art.Stroke(_check.transform,new Vector2(-0.24f,0),new Vector2(-0.06f,-0.16f),0.11f,Color.white,14);
            art.Stroke(_check.transform,new Vector2(-0.06f,-0.16f),new Vector2(0.24f,0.18f),0.11f,Color.white,14);
        }

        public void Refresh(GarageSnapshot snapshot, Func<Car,CarView> getCarView,
            bool isSelectedSource, bool isValidDestination, int reservedCapacity)
        {
            var t = _theme;
            bool done = snapshot.State == GarageState.Completed;
            var accent = snapshot.AssignedColor.HasValue ? t.For(snapshot.AssignedColor.Value) : t.GarageBorder;
            _border.color = accent;
            _body.color = done ? Color.Lerp(t.Mixed,accent,t.CompletedTint) :
                snapshot.State == GarageState.Empty ? t.Empty :
                snapshot.State == GarageState.Filling ? Color.Lerp(t.Mixed,accent,t.FillingTint) : t.Mixed;
            isSelectedSource &= !done;
            isValidDestination &= !done;
            _highlight.enabled = isSelectedSource || isValidDestination;
            if (isSelectedSource) _body.color = Color.Lerp(_body.color, t.Selected, 0.07f);
            _opening.color = _body.color;
            _opening.enabled = !done;
            _highlight.color = isSelectedSource ? t.Selected : t.Valid;
            _check.SetActive(done);
            _exit.SetActive(!done && snapshot.Cars.Count > 0);
            _label.color = isSelectedSource ? t.Selected : isValidDestination ? t.Valid : t.PrimaryText;
            _label.text = (isSelectedSource ? "SEND  " : isValidDestination ? "IN  " : "") +
                GarageId + (done ? "  LOCKED  " : "   ") + snapshot.Cars.Count + "/" + snapshot.Capacity + (reservedCapacity > 0 ? "  +1" : "");
            for (int i = 0; i < _slotMarks.Length; i++)
            {
                var color = t.GarageBorder;
                color.a = i < snapshot.Cars.Count ? t.OccupiedSlotOpacity : t.EmptySlotOpacity;
                _slotMarks[i].color = color;
            }
            for (int i=0; i<snapshot.Cars.Count; i++)
            {
                var view = getCarView(snapshot.Cars[i]);
                view.transform.SetParent(transform,false);
                view.transform.localPosition = _slots[i].localPosition;
                view.transform.localRotation = Quaternion.identity;
                view.SetMoving(false,_scale);
            }
        }

        public Vector2 ConnectionPoint(Vector2 node) =>
            (Vector2)transform.position + (node-(Vector2)transform.position).normalized * (Length/2);
    }
}
