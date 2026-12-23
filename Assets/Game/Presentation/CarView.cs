using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Presentation
{
    /// <summary>One visual object for one Domain car ID.</summary>
    public sealed class CarView : MonoBehaviour
    {
        private SpriteRenderer _body;
        private SpriteRenderer _selection;
        private TextMesh _idLabel;

        public int CarId { get; private set; }

        public void Initialize(Car car, Sprite carSprite, Sprite highlightSprite)
        {
            CarId = car.Id;
            var selectionObject = new GameObject("Next-to-exit highlight");
            selectionObject.transform.SetParent(transform, false);
            selectionObject.transform.localScale = new Vector3(1.22f, 1.12f, 1f);
            _selection = selectionObject.AddComponent<SpriteRenderer>();
            _selection.sprite = highlightSprite;
            _selection.color = new Color(1f, 0.83f, 0.24f, 0.9f);
            _selection.sortingOrder = 18;
            _selection.enabled = false;

            var bodyObject = new GameObject("Car body");
            bodyObject.transform.SetParent(transform, false);
            bodyObject.transform.localScale = new Vector3(0.43f, 0.62f, 1f);
            _body = bodyObject.AddComponent<SpriteRenderer>();
            _body.sprite = carSprite;
            _body.color = CarPalette.For(car.Color);
            _body.sortingOrder = 20;

            var labelObject = new GameObject("Car ID");
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 0f, -0.1f);
            _idLabel = labelObject.AddComponent<TextMesh>();
            _idLabel.text = car.Id.ToString();
            _idLabel.fontSize = 30;
            _idLabel.characterSize = 0.095f;
            _idLabel.anchor = TextAnchor.MiddleCenter;
            _idLabel.alignment = TextAlignment.Center;
            _idLabel.color = Color.white;
            _idLabel.GetComponent<MeshRenderer>().sortingOrder = 21;
        }

        public void SetNextToExit(bool isNextToExit, bool isSelectedSource)
        {
            if (_selection == null) return;
            _selection.enabled = isNextToExit;
            _selection.color = isSelectedSource
                ? new Color(1f, 0.83f, 0.24f, 0.98f)
                : new Color(1f, 0.83f, 0.24f, 0.55f);
        }
    }
}
