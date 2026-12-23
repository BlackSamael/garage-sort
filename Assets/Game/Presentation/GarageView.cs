using System;
using System.Collections.Generic;
using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Presentation
{
    /// <summary>Displays one read-only garage snapshot and its ordered car views.</summary>
    public sealed class GarageView : MonoBehaviour
    {
        private readonly List<CarView> _carViews = new List<CarView>();
        private SpriteRenderer _body;
        private SpriteRenderer _selection;
        private TextMesh _idLabel;
        private TextMesh _stateLabel;
        private Vector2 _exitDirection;
        private float _carSpacing;

        public int GarageId { get; private set; }
        public Collider2D HitTarget { get; private set; }

        public void Initialize(int garageId, Vector2 position, Vector2 exitDirection,
            Sprite garageSprite, Sprite highlightSprite)
        {
            GarageId = garageId;
            _exitDirection = exitDirection.sqrMagnitude > 0.001f ? exitDirection.normalized : Vector2.up;
            _carSpacing = 0.47f;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(_exitDirection.y, _exitDirection.x) * Mathf.Rad2Deg - 90f);

            var selectionObject = new GameObject("Garage highlight");
            selectionObject.transform.SetParent(transform, false);
            _selection = selectionObject.AddComponent<SpriteRenderer>();
            _selection.sprite = highlightSprite;
            _selection.color = new Color(1f, 0.8f, 0.25f, 0.65f);
            selectionObject.transform.localScale = new Vector3(2.58f, 3.32f, 1f);
            _selection.sortingOrder = 8;
            _selection.enabled = false;

            var bodyObject = new GameObject("Garage body");
            bodyObject.transform.SetParent(transform, false);
            _body = bodyObject.AddComponent<SpriteRenderer>();
            _body.sprite = garageSprite;
            bodyObject.transform.localScale = new Vector3(2.42f, 3.12f, 1f);
            _body.sortingOrder = 9;

            var collider = gameObject.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(2.3f, 3.9f);
            HitTarget = collider;

            _idLabel = CreateLabel("Garage ID", 32, 0.12f);
            _stateLabel = CreateLabel("Garage state", 26, 0.10f);
            _idLabel.transform.position = position - _exitDirection * 1.86f + Vector2.up * 0.20f;
            _stateLabel.transform.position = position - _exitDirection * 1.86f - Vector2.up * 0.13f;
        }

        public void Refresh(GarageSnapshot snapshot, Func<Car, CarView> getCarView,
            bool isSelectedSource, bool isValidDestination, int reservedCapacity)
        {
            var accent = snapshot.State == GarageState.Completed
                ? new Color(0.26f, 0.7f, 0.48f)
                : snapshot.State == GarageState.MixedSource
                    ? new Color(0.91f, 0.57f, 0.23f)
                    : snapshot.State == GarageState.Filling
                        ? new Color(0.31f, 0.52f, 0.75f)
                        : new Color(0.28f, 0.38f, 0.47f);
            _body.color = accent;

            var highlight = isSelectedSource || isValidDestination;
            _selection.enabled = highlight;
            _selection.color = isSelectedSource
                ? new Color(1f, 0.8f, 0.24f, 0.75f)
                : new Color(0.35f, 0.91f, 0.66f, 0.55f);

            _idLabel.text = "GARAGE " + snapshot.GarageId;
            _stateLabel.text = StateText(snapshot) + "  " + snapshot.Cars.Count + "/" + snapshot.Capacity +
                (reservedCapacity > 0 ? "  +" + reservedCapacity + " RESERVED" : string.Empty);
            _stateLabel.color = snapshot.AssignedColor.HasValue
                ? CarPalette.For(snapshot.AssignedColor.Value)
                : new Color(0.95f, 0.96f, 0.98f);

            _carViews.Clear();
            var count = snapshot.Cars.Count;
            for (var i = 0; i < count; i++)
            {
                var car = snapshot.Cars[i];
                var carView = getCarView(car);
                carView.transform.SetParent(transform, false);
                var exitOffset = 0.82f - (i * _carSpacing);
                carView.transform.localPosition = new Vector3(0f, exitOffset, -0.1f);
                carView.transform.localRotation = Quaternion.identity;
                carView.SetNextToExit(i == 0, i == 0 && isSelectedSource);
                _carViews.Add(carView);
            }
        }

        public Vector2 ConnectionPoint(Vector2 roadNodePosition)
        {
            var direction = (roadNodePosition - (Vector2)transform.position).normalized;
            return (Vector2)transform.position + direction * 1.58f;
        }

        private TextMesh CreateLabel(string labelName, int fontSize, float characterSize)
        {
            var labelObject = new GameObject(labelName);
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.localRotation = Quaternion.Inverse(transform.rotation);
            labelObject.transform.localScale = Vector3.one;
            var label = labelObject.AddComponent<TextMesh>();
            label.fontSize = fontSize;
            label.characterSize = characterSize;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(0.96f, 0.97f, 0.99f);
            label.GetComponent<MeshRenderer>().sortingOrder = 16;
            return label;
        }

        private string StateText(GarageSnapshot snapshot)
        {
            switch (snapshot.State)
            {
                case GarageState.Empty: return "EMPTY";
                case GarageState.MixedSource: return "MIXED SOURCE";
                case GarageState.Filling: return snapshot.AssignedColor.HasValue
                    ? snapshot.AssignedColor.Value.ToString().ToUpperInvariant() : "FILLING";
                case GarageState.Completed: return "COMPLETED";
                default: return snapshot.State.ToString().ToUpperInvariant();
            }
        }

    }
}
