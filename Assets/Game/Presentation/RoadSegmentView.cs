using UnityEngine;

namespace GarageSort.Presentation
{
    public sealed class RoadSegmentView : MonoBehaviour
    {
        public int SegmentId { get; private set; }
        public Vector2 VisualStart { get; private set; }
        public Vector2 VisualEnd { get; private set; }

        internal void Initialize(int id,Vector2 start,Vector2 end,bool blocked,VisualArt art)
        {
            SegmentId = id;
            VisualStart = start;
            VisualEnd = end;

            var t = art.Theme;
            if (blocked)
            {
                var block = art.Shape(transform, "Blocked", new Vector2(t.RoadWidth, t.MarkingWidth * 3),
                    t.Invalid, 4);
                block.transform.position = (start + end) / 2;
                block.transform.up = end - start;
            }
            var forward = (end-start).normalized*t.ArrowSize;
            var side = Vector2.Perpendicular(forward);
            var tip = Vector2.Lerp(start,end,0.62f);
            art.Stroke(transform,tip-forward+side,tip,t.MarkingWidth,t.Marking,3);
            art.Stroke(transform,tip-forward-side,tip,t.MarkingWidth,t.Marking,3);
        }
    }
}
