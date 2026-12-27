namespace GarageSort.Domain
{
    internal static class CarColorRules
    {
        internal static bool IsValid(CarColor color)
        {
            switch (color)
            {
                case CarColor.Red:
                case CarColor.Blue:
                case CarColor.Green:
                case CarColor.Yellow:
                case CarColor.Purple:
                    return true;
                default:
                    return false;
            }
        }
    }
}
