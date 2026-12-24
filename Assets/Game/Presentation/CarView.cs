using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Presentation
{
    public sealed class CarView : MonoBehaviour
    {
        private SpriteRenderer _shadow, _body, _details;
        public int CarId { get; private set; }

        internal void Initialize(Car car, VisualArt art)
        {
            CarId = car.Id;
            var theme = art.Theme;
            var size = new Vector2(0.8f,1.2f);
            _shadow = art.Shape(transform,"Shadow",size,new Color(0,0,0,theme.ShadowOpacity),18,sprite:art.Shadow);
            _shadow.transform.localPosition = theme.ShadowOffset;
            _body = art.Shape(transform,"Body",size,theme.For(car.Color),20,sprite:art.Body);
            _details = art.Shape(transform,"Details",size,Color.white,21,sprite:art.Details);
        }

        internal void SetMoving(bool moving, float scale)
        {
            transform.localScale = Vector3.one * scale;
            _shadow.sortingOrder = moving ? 40 : 18;
            _body.sortingOrder = moving ? 41 : 20;
            _details.sortingOrder = moving ? 42 : 21;
        }
    }
}
