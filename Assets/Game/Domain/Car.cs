namespace GarageSort.Domain
{
    /// <summary>An immutable car identity and color.</summary>
    public sealed class Car
    {
        /// <summary>Creates a car. Color validity is checked when a configuration or operation is validated.</summary>
        public Car(int id, CarColor color)
        {
            Id = id;
            Color = color;
        }

        /// <summary>Stable identity of this car within a level.</summary>
        public int Id { get; }

        /// <summary>Immutable car color.</summary>
        public CarColor Color { get; }
    }
}
