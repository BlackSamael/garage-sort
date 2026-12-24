using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Presentation
{
    [CreateAssetMenu(menuName = "Garage Sort/Visual Theme")]
    public sealed class GarageSortVisualTheme : ScriptableObject
    {
        [Header("Environment")]
        public Color Background = new Color32(237, 242, 247, 255);
        public Color Road = new Color32(82, 93, 107, 255);
        public Color RoadBorder = new Color32(212, 220, 228, 255);
        public Color Marking = new Color32(248, 250, 252, 255);
        [Range(0.01f, 2f)] public float RoadWidth = 1.5f;
        [Range(0.01f, 1f)] public float BorderWidth = 0.12f;
        [Range(0.01f, 1f)] public float MarkingWidth = 0.055f;
        [Range(0.01f, 1f)] public float ArrowSize = 0.17f;
        public float ShortBoardHeight = 19.2f;
        [Header("Garages")]
        public Color Empty = new Color32(203, 213, 225, 255);
        public Color Mixed = new Color32(255, 255, 255, 255);
        public Color GarageBorder = new Color32(148, 167, 190, 255);
        public Color Completed = new Color32(22, 118, 87, 255);
        [Range(0.01f, 1f)] public float FillingTint = 0.18f;
        [Range(0.01f, 1f)] public float CornerRadius = 0.34f;
        [Range(0.01f, 1f)] public float SlotSpacing = 0.09f;
        [Range(0.01f, 1f)] public float Padding = 0.18f;
        [Range(0.01f, 1f)] public float Outline = 0.07f;
        public Vector2 CarSize = new Vector2(0.82f, 1.5f);
        public float CompletedTint = 0.23f;
        public float EmptySlotOpacity = 0.22f;
        public float OccupiedSlotOpacity = 0.06f;
        public Vector2 GateCaptionOffset = new Vector2(-2.3f, 0f);
        [Header("Cars")]
        public Color Red = new Color32(239, 83, 80, 255);
        public Color Blue = new Color32(66, 133, 244, 255);
        public Color Green = new Color32(54, 185, 120, 255);
        public Color Yellow = new Color32(245, 197, 66, 255);
        public Color Purple = new Color32(161, 106, 232, 255);
        [Range(0.01f, 1f)] public float CarScale = 0.94f;
        [Range(0.01f, 1f)] public float ShadowOpacity = 0.22f;
        [Header("Interaction")]
        public Color Selected = new Color32(37, 99, 235, 255);
        public Color Valid = new Color32(0, 135, 101, 255);
        public Color Invalid = new Color32(197, 50, 69, 255);
        [Range(0.01f, 1f)] public float HighlightThickness = 0.07f;
        [Header("HUD")]
        public Color PrimaryText = new Color32(38, 51, 66, 255);
        public Color SecondaryText = new Color32(100, 116, 139, 255);
        public Color Panel = new Color32(255, 255, 255, 255);
        public Color Action = new Color32(37, 99, 235, 255);

        public Vector2 ShadowOffset = new Vector2(0.04f, -0.07f);
        [Header("Optional artwork")]
        public Sprite CarBody, CarDetails, CarShadow, GateBase, Barrier;

        public Color For(CarColor color) => color switch
        {
            CarColor.Red => Red,
            CarColor.Blue => Blue,
            CarColor.Green => Green,
            CarColor.Yellow => Yellow,
            CarColor.Purple => Purple,
            _ => throw new System.ArgumentOutOfRangeException(nameof(color))
        };
    }
}
