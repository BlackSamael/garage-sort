using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace GarageSort.Domain
{
    /// <summary>Immutable authored initial state for one garage.</summary>
    public sealed class GarageConfiguration
    {
        private readonly ReadOnlyCollection<Car> _initialCars;

        /// <summary>Creates an immutable copy of one garage's initial configuration.</summary>
        public GarageConfiguration(
            int garageId,
            int capacity,
            GarageState initialState,
            CarColor? assignedColor,
            IEnumerable<Car> initialCars,
            int? releaseStagingCapacity = null)
        {
            if (initialCars == null)
            {
                throw new ArgumentNullException(nameof(initialCars));
            }

            GarageId = garageId;
            Capacity = capacity;
            ReleaseStagingCapacity = releaseStagingCapacity ?? capacity;
            InitialState = initialState;
            InitialAssignedColor = assignedColor;
            _initialCars = Array.AsReadOnly(initialCars.ToArray());
        }

        /// <summary>Stable garage ID.</summary>
        public int GarageId { get; }

        /// <summary>Configured positive capacity.</summary>
        public int Capacity { get; }

        /// <summary>Per-garage capacity for released cars waiting for traffic movement.</summary>
        public int ReleaseStagingCapacity { get; }

        /// <summary>Authored initial garage state.</summary>
        public GarageState InitialState { get; }

        /// <summary>Initial assigned color, when required by the state.</summary>
        public CarColor? InitialAssignedColor { get; }

        /// <summary>Cars in queue order, with the exit-nearest car first.</summary>
        public IReadOnlyList<Car> InitialCars => _initialCars;

        /// <summary>Validates this garage's capacity, cars, and state/color invariants.</summary>
        public DomainResult Validate()
        {
            if (Capacity <= 0)
            {
                return DomainResult.Failure(
                    DomainErrorCode.InvalidCapacity,
                    $"Garage {GarageId} capacity must be greater than zero.");
            }

            if (ReleaseStagingCapacity <= 0)
            {
                return DomainResult.Failure(DomainErrorCode.InvalidCapacity,
                    $"Garage {GarageId} release staging capacity must be greater than zero.");
            }

            if (_initialCars.Count > Capacity)
            {
                return DomainResult.Failure(
                    DomainErrorCode.InitialOccupancyExceedsCapacity,
                    $"Garage {GarageId} starts with {_initialCars.Count} cars but capacity is {Capacity}.");
            }

            var carIds = new HashSet<int>();
            for (var i = 0; i < _initialCars.Count; i++)
            {
                var car = _initialCars[i];
                if (car == null)
                {
                    return DomainResult.Failure(
                        DomainErrorCode.InvalidCar,
                        $"Garage {GarageId} contains a null car at queue index {i}.");
                }

                if (!CarColorRules.IsValid(car.Color))
                {
                    return DomainResult.Failure(
                        DomainErrorCode.InvalidCarColor,
                        $"Car {car.Id} in garage {GarageId} has an invalid color value.");
                }

                if (!carIds.Add(car.Id))
                {
                    return DomainResult.Failure(
                        DomainErrorCode.DuplicateCarId,
                        $"Car ID {car.Id} appears more than once in garage {GarageId}.");
                }
            }

            if (InitialAssignedColor.HasValue && !CarColorRules.IsValid(InitialAssignedColor.Value))
            {
                return DomainResult.Failure(
                    DomainErrorCode.InvalidCarColor,
                    $"Garage {GarageId} has an invalid assigned color value.");
            }

            switch (InitialState)
            {
                case GarageState.Empty:
                    if (_initialCars.Count != 0 || InitialAssignedColor.HasValue)
                    {
                        return InvalidState("Empty garages must start with zero cars and no assigned color.");
                    }
                    break;

                case GarageState.MixedSource:
                    if (_initialCars.Count == 0 || InitialAssignedColor.HasValue)
                    {
                        return InvalidState("MixedSource garages must start with at least one car and no assigned color.");
                    }

                    if (_initialCars.Count == Capacity && TryGetUniformColor(out _))
                    {
                        return InvalidState("A full uniform initial garage must be configured as Completed, not MixedSource.");
                    }
                    break;

                case GarageState.Filling:
                    if (_initialCars.Count == 0 || !InitialAssignedColor.HasValue)
                    {
                        return InvalidState("Filling garages must start with at least one car and an assigned color.");
                    }

                    if (!AllCarsMatch(InitialAssignedColor.Value))
                    {
                        return InvalidState("Every initial car in a Filling garage must match its assigned color.");
                    }

                    if (_initialCars.Count == Capacity)
                    {
                        return InvalidState("A full uniform initial garage must be configured as Completed, not Filling.");
                    }
                    break;

                case GarageState.Completed:
                    if (_initialCars.Count != Capacity)
                    {
                        return InvalidState("Completed garages must start at configured capacity.");
                    }

                    if (!TryGetUniformColor(out var completedColor))
                    {
                        return InvalidState("Every car in a Completed garage must have the same color.");
                    }

                    if (!InitialAssignedColor.HasValue || InitialAssignedColor.Value != completedColor)
                    {
                        return InvalidState("A Completed garage's assigned color must match every car.");
                    }
                    break;

                case GarageState.Locked:
                    return DomainResult.Failure(
                        DomainErrorCode.UnsupportedGarageState,
                        "Locked garages have no finalized initial-state behavior and are unsupported.");

                default:
                    return InvalidState("Garage has an unknown initial state.");
            }

            return DomainResult.Success();
        }

        internal bool TryGetUniformColor(out CarColor color)
        {
            color = default(CarColor);
            if (_initialCars.Count == 0)
            {
                return false;
            }

            color = _initialCars[0].Color;
            for (var i = 1; i < _initialCars.Count; i++)
            {
                if (_initialCars[i].Color != color)
                {
                    return false;
                }
            }

            return true;
        }

        private bool AllCarsMatch(CarColor color)
        {
            for (var i = 0; i < _initialCars.Count; i++)
            {
                if (_initialCars[i].Color != color)
                {
                    return false;
                }
            }

            return true;
        }

        private DomainResult InvalidState(string message) =>
            DomainResult.Failure(DomainErrorCode.InvalidInitialState, $"Garage {GarageId}: {message}");
    }
}
