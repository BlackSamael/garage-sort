using UnityEngine;

namespace GarageSort.Presentation
{
    public sealed class RoadSegmentView : MonoBehaviour
    {
        public int SegmentId { get; private set; }
        public Vector2 VisualStart { get; private set; }
        public Vector2 VisualEnd { get; private set; }

        internal static void Surface(VisualArt art,Transform parent,Vector2 start,Vector2 end,bool blocked=false)
        {
            var t = art.Theme;
            art.Stroke(parent,start,end,t.RoadWidth+2*t.BorderWidth,t.RoadBorder,1);
            art.Stroke(parent,start,end,t.RoadWidth,blocked ? t.Invalid : t.Road,2);
        }

        internal void Initialize(int id,Vector2 start,Vector2 end,bool blocked,VisualArt art)
        {
            SegmentId = id;
            VisualStart = start;
            VisualEnd = end;
            Surface(art,transform,start,end,blocked);
            var t = art.Theme;
            var forward = (end-start).normalized*t.ArrowSize;
            var side = Vector2.Perpendicular(forward);
            var tip = Vector2.Lerp(start,end,0.7f);
            art.Stroke(transform,tip-forward+side,tip,t.MarkingWidth,t.Marking,3);
            art.Stroke(transform,tip-forward-side,tip,t.MarkingWidth,t.Marking,3);
        }
    }
}
