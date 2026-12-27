using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Owns runtime garages and authoritative garage/staging car ownership.</summary>
    public sealed partial class BoardState
    {
        private readonly Dictionary<int, Garage> _garagesById;
        private readonly List<int> _garageOrder;
        private readonly RoadNetwork _roadNetwork;
        private readonly List<StagedCarSnapshot> _trafficStaging = new List<StagedCarSnapshot>();
        private long _nextBatchId = 1;
        private long _nextReleaseSequence = 1;

        private BoardState(Dictionary<int, Garage> garagesById, List<int> garageOrder,
            InitialStateSnapshot initialSnapshot, RoadNetwork roadNetwork)
        {
            _garagesById = garagesById;
            _garageOrder = garageOrder;
            InitialSnapshot = initialSnapshot;
            _roadNetwork = roadNetwork;
        }

        /// <summary>Unchanging state captured when this board was created.</summary>
        public InitialStateSnapshot InitialSnapshot { get; }

        /// <summary>Whether one or more cars are owned by release staging.</summary>
        public bool HasStagedCars => _trafficStaging.Count > 0;

        /// <summary>Staged traffic cars in global release order.</summary>
        public IReadOnlyList<StagedCarSnapshot> GetStagedCars()
        {
            var copies = new List<StagedCarSnapshot>(_trafficStaging.Count);
            for (var i = 0; i < _trafficStaging.Count; i++)
            {
                var car = _trafficStaging[i];
                copies.Add(new StagedCarSnapshot(car.Car, car.SourceGarageId, car.BatchId,
                    car.BatchOrder, car.ReleaseSequence));
            }
            return new ReadOnlyCollection<StagedCarSnapshot>(copies);
        }

        /// <summary>Number of staged cars released from one garage.</summary>
        public DomainResult<int> GetStagedCarCount(int garageId)
        {
            if (!_garagesById.ContainsKey(garageId))
                return DomainResult<int>.Failure(DomainErrorCode.GarageNotFound,
                    $"Garage {garageId} was not found.");
            var count = 0;
            for (var i = 0; i < _trafficStaging.Count; i++)
                if (_trafficStaging[i].SourceGarageId == garageId) count++;
            return DomainResult<int>.Success(count);
        }

        /// <summary>Whether all garage-owned cars are completed and no cars remain in release staging.</summary>
        public bool IsWon
        {
            get
            {
                if (_trafficStaging.Count > 0 || _trafficCars.Count > 0 || _garageOrder.Count == 0)
                {
                    return false;
                }

                var hasCompletedGarage = false;
                for (var i = 0; i < _garageOrder.Count; i++)
                {
                    var state = _garagesById[_garageOrder[i]].State;
                    if (state == GarageState.Completed)
                    {
                        hasCompletedGarage = true;
                    }
                    else if (state != GarageState.Empty)
                    {
                        return false;
                    }
                }

                return hasCompletedGarage;
            }
        }

        /// <summary>
        /// A quiescent board cannot progress if no release is legal. With no traffic,
        /// advancing a tick cannot change any garage, reservation, gate or queue.
        /// Circulating traffic is deliberately never classified as a loss here.
        /// </summary>
        public bool IsLost => _isLost;

        private bool _isLost;

        private bool IsQuiescentAndUnplayable()
        {
            if (IsWon || _trafficStaging.Count != 0 || _trafficCars.Count != 0) return false;
            foreach (int id in _garageOrder)
                if (CanReleaseBatch(id)) return false;
            return true;
        }

        private bool CanReleaseBatch(int garageId)
        {
            var garage = _garagesById[garageId];
            var count = garage.GetExitColorBatchCount();
            if (!count.IsSuccess) return false;
            int staged = 0;
            foreach (var car in _trafficStaging)
                if (car.SourceGarageId == garageId) staged++;
            return count.Value <= garage.ReleaseStagingCapacity - staged;
        }

        /// <summary>Creates and validates a fresh board from garage configurations.</summary>
        public static DomainResult<BoardState> Create(IEnumerable<GarageConfiguration> configurations) =>
            Create(configurations, null);

        /// <summary>Creates a fresh board with an immutable authored road network.</summary>
        public static DomainResult<BoardState> Create(IEnumerable<GarageConfiguration> configurations, RoadNetwork roadNetwork)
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

            if (roadNetwork != null)
            {
                for (var i = 0; i < configurationList.Count; i++)
                {
                    if (!roadNetwork.HasConnection(configurationList[i].GarageId))
                    {
                        return DomainResult<BoardState>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                            $"Garage {configurationList[i].GarageId} has no direct road-node connection.");
                    }
                }

                for (var i = 0; i < roadNetwork.GarageConnections.Count; i++)
                {
                    var connectedGarageId = roadNetwork.GarageConnections[i].GarageId;
                    if (!garageIds.Contains(connectedGarageId))
                    {
                        return DomainResult<BoardState>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                            $"Road network connection references missing garage {connectedGarageId}.");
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
            return DomainResult<BoardState>.Success(new BoardState(garages, order, snapshot, roadNetwork));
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

        /// <summary>Returns whether a configured Traffic Gate currently permits passage.</summary>
        public DomainResult<bool> IsTrafficGateOpen(int gateId)
        {
            if (_roadNetwork == null || !_roadNetwork.TryGetGate(gateId, out var gate))
            {
                return DomainResult<bool>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                    $"Traffic gate {gateId} is not configured on this board.");
            }

            return DomainResult<bool>.Success(_garagesById[gate.UnlockGarageId].State == GarageState.Completed);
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

            if (GetReservationCount(garageId) > 0)
                return DomainResult.Failure(DomainErrorCode.GarageFull,
                    $"Garage {garageId} has traffic reservations. Use traffic admission to consume them.");

            var result = garage.TryReceive(incomingCar);
            if (result.IsSuccess) _isLost = false;
            return result;
        }

        /// <summary>
        /// Atomically releases the complete consecutive same-color prefix at the garage exit
        /// into that garage's configured release staging area.
        /// </summary>
        public DomainResult<BatchReleaseResult> ReleaseBatch(int garageId)
        {
            if (!_garagesById.TryGetValue(garageId, out var garage))
                return DomainResult<BatchReleaseResult>.Failure(DomainErrorCode.GarageNotFound,
                    $"Garage {garageId} was not found.");

            var batchCount = garage.GetExitColorBatchCount();
            if (!batchCount.IsSuccess)
                return DomainResult<BatchReleaseResult>.Failure(batchCount.Error.Code, batchCount.Error.Message);

            var stagedCount = 0;
            for (var i = 0; i < _trafficStaging.Count; i++)
                if (_trafficStaging[i].SourceGarageId == garageId) stagedCount++;
            var available = garage.ReleaseStagingCapacity - stagedCount;
            if (batchCount.Value > available)
                return DomainResult<BatchReleaseResult>.Failure(DomainErrorCode.InsufficientStagingCapacity,
                    $"Garage {garageId} needs {batchCount.Value} staging spaces but only {available} are available.");

            // All checks happen before either the garage queue or staging ownership changes.
            var released = garage.ReleaseExitColorBatch(batchCount.Value);
            if (!released.IsSuccess)
                return DomainResult<BatchReleaseResult>.Failure(released.Error.Code, released.Error.Message);

            var batchId = _nextBatchId++;
            var batch = new List<StagedCarSnapshot>(released.Value.Count);
            for (var i = 0; i < released.Value.Count; i++)
            {
                var staged = new StagedCarSnapshot(released.Value[i], garageId, batchId, i,
                    _nextReleaseSequence++);
                _trafficStaging.Add(staged);
                _releaseTicks.Add(staged.ReleaseSequence, TrafficTick);
                batch.Add(staged);
            }
            return DomainResult<BatchReleaseResult>.Success(new BatchReleaseResult(garageId, batchId, batch));
        }

        /// <summary>Reconstructs the original board and clears all traffic staging and release counters.</summary>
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
                    snapshot.Cars,
                    snapshot.ReleaseStagingCapacity);
                var garage = Garage.Create(configuration).Value;
                garages.Add(garage.GarageId, garage);
                order.Add(garage.GarageId);
            }

            var restarted = new BoardState(garages, order, InitialSnapshot, _roadNetwork);
            restarted._trafficConfiguration = _trafficConfiguration;
            restarted._itineraries = _itineraries;
            return restarted;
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

            for (var i = 0; i < _trafficStaging.Count; i++)
                if (_trafficStaging[i].Car.Id == carId) return true;
            for (var i = 0; i < _trafficCars.Count; i++)
                if (_trafficCars[i].Release.Car.Id == carId) return true;
            return false;
        }
    }
}
