using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Owns runtime garage state and the immutable initial snapshot for restart.</summary>
    public sealed class BoardState
    {
        private readonly Dictionary<int, Garage> _garagesById;
        private readonly List<int> _garageOrder;

        private BoardState(Dictionary<int, Garage> garagesById, List<int> garageOrder, InitialStateSnapshot initialSnapshot)
        {
            _garagesById = garagesById;
            _garageOrder = garageOrder;
            InitialSnapshot = initialSnapshot;
        }

        /// <summary>Unchanging state captured when this board was created.</summary>
        public InitialStateSnapshot InitialSnapshot { get; }

        /// <summary>Creates and validates a fresh board from garage configurations.</summary>
        public static DomainResult<BoardState> Create(IEnumerable<GarageConfiguration> configurations)
        {
            if (configurations == null)
            {
                return DomainResult<BoardState>.Failure(DomainErrorCode.InvalidConfiguration, "Garage configurations cannot be null.");
            }

            var configurationList = new List<GarageConfiguration>();
            foreach (var configuration in configurations)
            {
                if (configuration == null)
                {
                    return DomainResult<BoardState>.Failure(DomainErrorCode.InvalidConfiguration, "Garage configuration cannot be null.");
                }

                configurationList.Add(configuration);
            }

            var garageIds = new HashSet<int>();
            var carIds = new HashSet<int>();
            for (var i = 0; i < configurationList.Count; i++)
            {
                var configuration = configurationList[i];
                if (!garageIds.Add(configuration.GarageId))
                {
                    return DomainResult<BoardState>.Failure(
                        DomainErrorCode.DuplicateGarageId,
                        $"Garage ID {configuration.GarageId} appears more than once in the level.");
                }

                var validation = configuration.Validate();
                if (!validation.IsSuccess)
                {
                    return DomainResult<BoardState>.Failure(validation.Error.Code, validation.Error.Message);
                }

                for (var carIndex = 0; carIndex < configuration.InitialCars.Count; carIndex++)
                {
                    var car = configuration.InitialCars[carIndex];
                    if (!carIds.Add(car.Id))
                    {
                        return DomainResult<BoardState>.Failure(
                            DomainErrorCode.DuplicateCarId,
                            $"Car ID {car.Id} appears more than once in the level.");
                    }
                }
            }

            var garages = new Dictionary<int, Garage>(configurationList.Count);
            var order = new List<int>(configurationList.Count);
            var initialSnapshots = new List<GarageSnapshot>(configurationList.Count);
            for (var i = 0; i < configurationList.Count; i++)
            {
                var createdGarage = Garage.Create(configurationList[i]);
                var garage = createdGarage.Value;
                garages.Add(garage.GarageId, garage);
                order.Add(garage.GarageId);
                initialSnapshots.Add(garage.CaptureSnapshot());
            }

            var snapshot = new InitialStateSnapshot(initialSnapshots);
            return DomainResult<BoardState>.Success(new BoardState(garages, order, snapshot));
        }

        /// <summary>Returns an immutable view of a garage by ID.</summary>
        public DomainResult<GarageSnapshot> GetGarage(int garageId)
        {
            if (!_garagesById.TryGetValue(garageId, out var garage))
            {
                return DomainResult<GarageSnapshot>.Failure(DomainErrorCode.GarageNotFound, $"Garage {garageId} was not found.");
            }

            return DomainResult<GarageSnapshot>.Success(garage.CaptureSnapshot());
        }

        /// <summary>Returns immutable views of all garages in configuration order.</summary>
        public IReadOnlyList<GarageSnapshot> GetGarages()
        {
            var snapshots = new List<GarageSnapshot>(_garageOrder.Count);
            for (var i = 0; i < _garageOrder.Count; i++)
            {
                snapshots.Add(_garagesById[_garageOrder[i]].CaptureSnapshot());
            }

            return new ReadOnlyCollection<GarageSnapshot>(snapshots);
        }

        /// <summary>Receives one car after validating the garage and level-wide identity.</summary>
        public DomainResult TryReceive(int garageId, Car incomingCar)
        {
            if (!_garagesById.TryGetValue(garageId, out var garage))
            {
                return DomainResult.Failure(DomainErrorCode.GarageNotFound, $"Garage {garageId} was not found.");
            }

            if (incomingCar == null)
            {
                return DomainResult.Failure(DomainErrorCode.InvalidCar, "Incoming car cannot be null.");
            }

            if (ContainsCarId(incomingCar.Id))
            {
                return DomainResult.Failure(DomainErrorCode.DuplicateCarId, $"Car ID {incomingCar.Id} is already present on the board.");
            }

            return garage.TryReceive(incomingCar);
        }

        /// <summary>Releases exactly one car, the car nearest the selected garage's exit.</summary>
        public DomainResult<Car> TryReleaseNextCar(int garageId)
        {
            if (!_garagesById.TryGetValue(garageId, out var garage))
            {
                return DomainResult<Car>.Failure(DomainErrorCode.GarageNotFound, $"Garage {garageId} was not found.");
            }

            return garage.TryReleaseNextCar();
        }

        /// <summary>Reconstructs the exact initial board as a fresh object with fresh garage queues.</summary>
        public BoardState Restart()
        {
            var garages = new Dictionary<int, Garage>(_garageOrder.Count);
            var order = new List<int>(_garageOrder.Count);
            for (var i = 0; i < InitialSnapshot.Garages.Count; i++)
            {
                var snapshot = InitialSnapshot.Garages[i];
                var configuration = new GarageConfiguration(
                    snapshot.GarageId,
                    snapshot.Capacity,
                    snapshot.State,
                    snapshot.AssignedColor,
                    snapshot.Cars);
                var garage = Garage.Create(configuration).Value;
                garages.Add(garage.GarageId, garage);
                order.Add(garage.GarageId);
            }

            return new BoardState(garages, order, InitialSnapshot);
        }

        private bool ContainsCarId(int carId)
        {
            for (var i = 0; i < _garageOrder.Count; i++)
            {
                if (_garagesById[_garageOrder[i]].ContainsCarId(carId))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
