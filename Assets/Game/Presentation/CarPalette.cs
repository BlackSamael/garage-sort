using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Presentation
{
    internal static class CarPalette
    {
        public static Color For(CarColor color)
        {
            switch (color)
            {
                case CarColor.Red: return new Color(0.91f, 0.24f, 0.22f);
                case CarColor.Blue: return new Color(0.20f, 0.48f, 0.92f);
                case CarColor.Green: return new Color(0.20f, 0.72f, 0.43f);
                case CarColor.Yellow: return new Color(0.98f, 0.72f, 0.16f);
                case CarColor.Purple: return new Color(0.66f, 0.36f, 0.84f);
                default: return Color.magenta;
            }
        }
    }
}
