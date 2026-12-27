using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Domain aggregate that owns one garage's state and ordered car queue.</summary>
    public sealed class Garage
    {
        private readonly List<Car> _cars;
        private readonly ReadOnlyCollection<Car> _carsView;

        private Garage(GarageConfiguration configuration)
        {
            GarageId = configuration.GarageId;
            Capacity = configuration.Capacity;
            ReleaseStagingCapacity = configuration.ReleaseStagingCapacity;
            State = configuration.InitialState;
            AssignedColor = configuration.InitialAssignedColor;
            _cars = new List<Car>(configuration.InitialCars.Count);
            for (var i = 0; i < configuration.InitialCars.Count; i++)
            {
                var car = configuration.InitialCars[i];
                _cars.Add(new Car(car.Id, car.Color));
            }

            _carsView = _cars.AsReadOnly();
        }

        /// <summary>Stable garage ID.</summary>
        public int GarageId { get; }

        /// <summary>Configured capacity, fixed for this runtime garage.</summary>
        public int Capacity { get; }

        /// <summary>Configured capacity of this garage's release staging area.</summary>
        public int ReleaseStagingCapacity { get; }

        /// <summary>Current state.</summary>
        public GarageState State { get; private set; }

        /// <summary>Assigned color for Filling or Completed garages.</summary>
        public CarColor? AssignedColor { get; private set; }

        /// <summary>Cars in queue order. Callers cannot mutate the queue.</summary>
        public IReadOnlyList<Car> Cars => _carsView;

        /// <summary>The car nearest the exit, or null when the garage is empty.</summary>
        public Car NextCarToExit => _cars.Count == 0 ? null : _cars[0];

        /// <summary>Creates a garage only when its initial configuration is valid.</summary>
        public static DomainResult<Garage> Create(GarageConfiguration configuration)
        {
            if (configuration == null)
            {
                return DomainResult<Garage>.Failure(DomainErrorCode.InvalidConfiguration, "Garage configuration cannot be null.");
            }

            var validation = configuration.Validate();
            if (!validation.IsSuccess)
            {
                return DomainResult<Garage>.Failure(validation.Error.Code, validation.Error.Message);
            }

            return DomainResult<Garage>.Success(new Garage(configuration));
        }

        /// <summary>Validates whether an incoming car may enter without changing state.</summary>
        public DomainResult CanReceive(Car incomingCar)
        {
            if (incomingCar == null)
            {
                return DomainResult.Failure(DomainErrorCode.InvalidCar, "Incoming car cannot be null.");
            }

            if (!CarColorRules.IsValid(incomingCar.Color))
            {
                return DomainResult.Failure(DomainErrorCode.InvalidCarColor, $"Car {incomingCar.Id} has an invalid color value.");
            }

            if (ContainsCarId(incomingCar.Id))
            {
                return DomainResult.Failure(DomainErrorCode.DuplicateCarId, $"Car ID {incomingCar.Id} is already in garage {GarageId}.");
            }

            if (State == GarageState.Completed)
            {
                return DomainResult.Failure(DomainErrorCode.GarageCompleted, $"Completed garage {GarageId} cannot receive cars.");
            }

            if (State == GarageState.Locked)
            {
                return DomainResult.Failure(DomainErrorCode.UnsupportedGarageState, $"Locked garage {GarageId} is unsupported.");
            }

            if (_cars.Count >= Capacity)
            {
                return DomainResult.Failure(DomainErrorCode.GarageFull, $"Garage {GarageId} is full.");
            }

            switch (State)
            {
                case GarageState.Empty:
                    return _cars.Count == 0 && !AssignedColor.HasValue
                        ? DomainResult.Success()
                        : DomainResult.Failure(DomainErrorCode.InvalidConfiguration, $"Empty garage {GarageId} has inconsistent runtime state.");

                case GarageState.MixedSource:
                    if (_cars.Count == 0 || AssignedColor.HasValue)
                    {
                        return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, $"MixedSource garage {GarageId} has inconsistent runtime state.");
                    }

                    return incomingCar.Color == _cars[0].Color
                        ? DomainResult.Success()
                        : DomainResult.Failure(DomainErrorCode.ColorMismatch, $"Car {incomingCar.Id} must match the next-to-exit car in MixedSource garage {GarageId}.");

                case GarageState.Filling:
                    if (!AssignedColor.HasValue)
                    {
                        return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, $"Filling garage {GarageId} has no assigned color.");
                    }

                    return incomingCar.Color == AssignedColor.Value
                        ? DomainResult.Success()
                        : DomainResult.Failure(DomainErrorCode.ColorMismatch, $"Car {incomingCar.Id} does not match the assigned color of garage {GarageId}.");

                default:
                    return DomainResult.Failure(DomainErrorCode.UnsupportedGarageState, $"Garage {GarageId} has an unsupported state.");
            }
        }

        /// <summary>Receives one valid car at the far end of the ordered queue.</summary>
        public DomainResult TryReceive(Car incomingCar)
        {
            var validation = CanReceive(incomingCar);
            if (!validation.IsSuccess)
            {
                return validation;
            }

            _cars.Add(new Car(incomingCar.Id, incomingCar.Color));
            if (State == GarageState.Empty)
            {
                AssignedColor = incomingCar.Color;
                State = GarageState.Filling;
            }

            CompleteIfFullAndUniform();
            return DomainResult.Success();
        }

        // The board has already validated and reserved this car's slot and color.
        // A MixedSource exit may have changed since the reservation was made.
        internal DomainResult ReceiveReserved(Car car)
        {
            if (car == null || !CarColorRules.IsValid(car.Color) || ContainsCarId(car.Id) ||
                State == GarageState.Completed || State == GarageState.Locked || _cars.Count >= Capacity)
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration,
                    $"Reserved admission to garage {GarageId} is inconsistent.");
            _cars.Add(new Car(car.Id, car.Color));
            if (State == GarageState.Empty)
            {
                State = GarageState.Filling;
                AssignedColor = car.Color;
            }
            CompleteIfFullAndUniform();
            return DomainResult.Success();
        }

        /// <summary>Returns the size of the same-color queue prefix at the exit without mutation.</summary>
        internal DomainResult<int> GetExitColorBatchCount()
        {
            if (State == GarageState.Completed)
            {
                return DomainResult<int>.Failure(DomainErrorCode.GarageCompleted, $"Completed garage {GarageId} cannot release cars.");
            }

            if (State == GarageState.Locked)
            {
                return DomainResult<int>.Failure(DomainErrorCode.UnsupportedGarageState, $"Locked garage {GarageId} is unsupported.");
            }

            if (_cars.Count == 0)
            {
                return DomainResult<int>.Failure(DomainErrorCode.GarageEmpty, $"Garage {GarageId} is empty.");
            }

            var exitColor = _cars[0].Color;
            var count = 1;
            while (count < _cars.Count && _cars[count].Color == exitColor) count++;
            return DomainResult<int>.Success(count);
        }

        /// <summary>Removes a validated same-color prefix and returns defensive car copies.</summary>
        internal DomainResult<IReadOnlyList<Car>> ReleaseExitColorBatch(int count)
        {
            var available = GetExitColorBatchCount();
            if (!available.IsSuccess)
                return DomainResult<IReadOnlyList<Car>>.Failure(available.Error.Code, available.Error.Message);
            if (count <= 0 || count > available.Value)
                return DomainResult<IReadOnlyList<Car>>.Failure(DomainErrorCode.InvalidConfiguration,
                    $"Garage {GarageId} cannot release a batch of {count} cars from its exit.");

            var released = new List<Car>(count);
            for (var i = 0; i < count; i++) released.Add(new Car(_cars[i].Id, _cars[i].Color));
            _cars.RemoveRange(0, count);
            if (_cars.Count == 0)
            {
                State = GarageState.Empty;
                AssignedColor = null;
            }

            return DomainResult<IReadOnlyList<Car>>.Success(released.AsReadOnly());
        }

        /// <summary>Creates an immutable copy of current garage state.</summary>
        public GarageSnapshot CaptureSnapshot() =>
            new GarageSnapshot(GarageId, Capacity, ReleaseStagingCapacity, State, AssignedColor, _cars);

        internal bool ContainsCarId(int carId)
        {
            for (var i = 0; i < _cars.Count; i++)
            {
                if (_cars[i].Id == carId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Restores a traffic-owned car to an exact prior queue position and garage state.</summary>
        internal DomainResult RestoreCarAtQueuePosition(Car car, int queueIndex, GarageState previousState,
            CarColor? previousAssignedColor)
        {
            if (car == null || !CarColorRules.IsValid(car.Color))
            {
                return DomainResult.Failure(DomainErrorCode.InvalidCar, "A valid traffic-owned car is required for restoration.");
            }

            if (queueIndex < 0 || queueIndex > _cars.Count)
            {
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration,
                    $"Queue index {queueIndex} is invalid for garage {GarageId} restoration.");
            }

            if (ContainsCarId(car.Id))
            {
                return DomainResult.Failure(DomainErrorCode.DuplicateCarId,
                    $"Car ID {car.Id} is already present in source garage {GarageId}.");
            }

            if (previousState == GarageState.Completed || previousState == GarageState.Locked ||
                (previousAssignedColor.HasValue && !CarColorRules.IsValid(previousAssignedColor.Value)))
            {
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration,
                    $"Prior state for garage {GarageId} cannot be restored.");
            }

            _cars.Insert(queueIndex, new Car(car.Id, car.Color));
            State = previousState;
            AssignedColor = previousAssignedColor;
            return DomainResult.Success();
        }

        private void CompleteIfFullAndUniform()
        {
            if (_cars.Count != Capacity || _cars.Count == 0)
            {
                return;
            }

            var uniformColor = _cars[0].Color;
            for (var i = 1; i < _cars.Count; i++)
            {
                if (_cars[i].Color != uniformColor)
                {
                    return;
                }
            }

            AssignedColor = uniformColor;
            State = GarageState.Completed;
        }
    }
}
