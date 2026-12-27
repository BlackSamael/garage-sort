using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Immutable read-only view of a garage's current state.</summary>
    public sealed class GarageSnapshot
    {
        private readonly ReadOnlyCollection<Car> _cars;

        internal GarageSnapshot(int garageId, int capacity, int releaseStagingCapacity,
            GarageState state, CarColor? assignedColor, IEnumerable<Car> cars)
        {
            GarageId = garageId;
            Capacity = capacity;
            ReleaseStagingCapacity = releaseStagingCapacity;
            State = state;
            AssignedColor = assignedColor;
            var copy = new List<Car>();
            foreach (var car in cars)
            {
                copy.Add(new Car(car.Id, car.Color));
            }

            _cars = copy.AsReadOnly();
        }

        /// <summary>Stable garage ID.</summary>
        public int GarageId { get; }

        /// <summary>Configured capacity.</summary>
        public int Capacity { get; }

        /// <summary>Configured release staging capacity for this garage.</summary>
        public int ReleaseStagingCapacity { get; }

        /// <summary>Current state.</summary>
        public GarageState State { get; }

        /// <summary>Current assigned color, if any.</summary>
        public CarColor? AssignedColor { get; }

        /// <summary>Cars in queue order, with exit-nearest first.</summary>
        public IReadOnlyList<Car> Cars => _cars;

        /// <summary>The car nearest the exit, or null when the garage is empty.</summary>
        public Car NextCarToExit => _cars.Count == 0 ? null : _cars[0];
    }
}
