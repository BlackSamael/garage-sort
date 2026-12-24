using System.Collections.Generic;
using UnityEngine;

namespace GarageSort.Presentation
{
    // Scene-owned atlas substitutes. Only generated assets belong to this cache.
    internal sealed class VisualArt
    {
        private readonly List<Sprite> _generated = new List<Sprite>();
        public readonly GarageSortVisualTheme Theme;
        public readonly Sprite Round, Body, Details, Shadow, Base, Arm;

        public VisualArt(GarageSortVisualTheme theme)
        {
            Theme = theme;
            Round = Make(96, 96, (x,y) => Box(x,y,48,48,96,96,44) ? Color.white : Color.clear);
            Body = theme.CarBody ? theme.CarBody : Make(96, 144, (x,y) =>
                Box(x,y,48,72,80,140,22) ? Color.white : Color.clear);
            Shadow = theme.CarShadow ? theme.CarShadow : Body;
            Details = theme.CarDetails ? theme.CarDetails : Make(96,144, Detail);
            Base = theme.GateBase ? theme.GateBase : Round;
            Arm = theme.Barrier ? theme.Barrier : Make(144,28,(x,y) =>
                (x+y/2)%44 < 20 ? theme.Red : Color.white);
        }

        private static bool Box(int x,int y,int cx,int cy,int w,int h,int radius)
        {
            int dx = Mathf.Max(0, Mathf.Abs(x-cx)-w/2+radius);
            int dy = Mathf.Max(0, Mathf.Abs(y-cy)-h/2+radius);
            return dx*dx+dy*dy <= radius*radius;
        }

        private static Color Detail(int x,int y)
        {
            int side = x < 48 ? x : 95-x;
            if (Box(side,y,6,36,12,25,4) || Box(side,y,6,107,12,25,4))
                return new Color32(33,45,62,255);
            if (Box(x,y,48,95,64,28,9) || Box(x,y,48,40,58,16,6))
                return new Color32(40,62,86,255);
            if (Box(side,y,25,128,17,9,4)) return Color.white;
            if (Box(side,y,24,14,13,6,2)) return new Color32(146,35,57,255);
            return Color.clear;
        }

        private Sprite Make(int w,int h,System.Func<int,int,Color> pixel)
        {
            var texture = new Texture2D(w,h,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w*h];
            for (int y=0; y<h; y++)
                for (int x=0; x<w; x++) pixels[y*w+x] = pixel(x,y);
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            var sprite = Sprite.Create(texture,new Rect(0,0,w,h),Vector2.one*0.5f,96,0,
                SpriteMeshType.FullRect,Vector4.one * (w == h ? 44 : 0));
            _generated.Add(sprite);
            return sprite;
        }

        public void Dispose()
        {
            foreach (var sprite in _generated)
            {
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
        }

        public SpriteRenderer Shape(Transform parent,string name,Vector2 size,Color color,int order,
            float radius = 0.1f, Sprite sprite = null)
        {
            var view = new GameObject(name).AddComponent<SpriteRenderer>();
            view.transform.SetParent(parent,false);
            view.sprite = sprite ? sprite : Round;
            view.color = color;
            view.sortingOrder = order;
            if (view.sprite == Round)
            {
                float scale = Mathf.Clamp(radius * 96 / 44,0.01f,Mathf.Min(size.x,size.y));
                view.drawMode = SpriteDrawMode.Sliced;
                view.size = size / scale;
                view.transform.localScale = Vector3.one * scale;
            }
            else
            {
                var bounds = sprite.bounds.size;
                view.transform.localScale = new Vector3(size.x/bounds.x,size.y/bounds.y,1);
            }
            return view;
        }

        public TextMesh Label(Transform parent,Vector2 offset,float height,int order)
        {
            var label = new GameObject("Label").AddComponent<TextMesh>();
            label.transform.SetParent(parent,false);
            label.transform.position = parent.position + (Vector3)offset;
            label.transform.rotation = Quaternion.identity;
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 64;
            label.fontStyle = FontStyle.Bold;
            label.characterSize = height * 10 / 64;
            label.color = Theme.PrimaryText;
            label.GetComponent<MeshRenderer>().sortingOrder = order;
            return label;
        }

        public void Stroke(Transform parent,Vector2 a,Vector2 b,float width,Color color,int order)
        {
            var delta = b-a;
            var line = Shape(parent,"Stroke",new Vector2(delta.magnitude+width,width),color,order,width/2);
            line.transform.localPosition = (a+b)/2;
            line.transform.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        }
    }
}
