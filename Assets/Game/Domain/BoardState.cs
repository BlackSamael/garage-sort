using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Owns runtime garages, road availability, and authoritative transfer state.</summary>
    public sealed class BoardState
    {
        private readonly Dictionary<int, Garage> _garagesById;
        private readonly List<int> _garageOrder;
        private readonly RoadNetwork _roadNetwork;
        private ActiveTransferState _activeTransfer;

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

        /// <summary>Whether one car is currently owned by the in-transit state.</summary>
        public bool HasActiveTransfer => _activeTransfer != null;

        /// <summary>Whether every remaining car is in a completed garage and no car is in transit.</summary>
        public bool IsWon
        {
            get
            {
                if (_activeTransfer != null || _garageOrder.Count == 0)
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

        /// <summary>Whether at least one source/destination pair currently passes Domain validation.</summary>
        public bool HasLegalTransfer()
        {
            if (_activeTransfer != null) return false;
            for (var sourceIndex = 0; sourceIndex < _garageOrder.Count; sourceIndex++)
            {
                var source = _garagesById[_garageOrder[sourceIndex]];
                if (source.Cars.Count == 0) continue;
                for (var destinationIndex = 0; destinationIndex < _garageOrder.Count; destinationIndex++)
                {
                    if (sourceIndex == destinationIndex) continue;
                    if (CanBeginTransfer(source.GarageId, _garageOrder[destinationIndex]).IsSuccess) return true;
                }
            }
            return false;
        }

        /// <summary>Whether unsorted cars remain and no legal transfer can be started.</summary>
        public bool IsLost
        {
            get
            {
                if (_activeTransfer != null) return false;
                var hasUnsortedCars = false;
                for (var i = 0; i < _garageOrder.Count; i++)
                {
                    var garage = _garagesById[_garageOrder[i]];
                    if (garage.State != GarageState.Completed && garage.Cars.Count > 0)
                    {
                        hasUnsortedCars = true;
                        break;
                    }
                }
                return hasUnsortedCars && !HasLegalTransfer();
            }
        }

        /// <summary>Immutable current transfer information, or null when no transfer is active.</summary>
        public TransferSnapshot ActiveTransfer => _activeTransfer == null ? null : _activeTransfer.Capture();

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

        /// <summary>Returns the number of destination slots reserved by an active transfer.</summary>
        public DomainResult<int> GetReservedCapacity(int garageId)
        {
            if (!_garagesById.ContainsKey(garageId))
            {
                return DomainResult<int>.Failure(DomainErrorCode.GarageNotFound, $"Garage {garageId} was not found.");
            }

            return DomainResult<int>.Success(_activeTransfer != null &&
                _activeTransfer.DestinationGarageId == garageId ? 1 : 0);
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
            if (_activeTransfer != null)
            {
                return DomainResult.Failure(DomainErrorCode.TransferInProgress,
                    "Board garage contents cannot be changed while a transfer is active.");
            }

            if (_roadNetwork != null)
            {
                return DomainResult.Failure(DomainErrorCode.TransferRequired,
                    "Boards with a road network can receive cars only by completing a Domain transfer.");
            }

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

        /// <summary>Releases exactly one car outside a transfer lifecycle.</summary>
        public DomainResult<Car> TryReleaseNextCar(int garageId)
        {
            if (_activeTransfer != null)
            {
                return DomainResult<Car>.Failure(DomainErrorCode.TransferInProgress,
                    "Board garage contents cannot be changed while a transfer is active.");
            }

            if (_roadNetwork != null)
            {
                return DomainResult<Car>.Failure(DomainErrorCode.TransferRequired,
                    "Boards with a road network can release cars only by beginning a Domain transfer.");
            }

            if (!_garagesById.TryGetValue(garageId, out var garage))
            {
                return DomainResult<Car>.Failure(DomainErrorCode.GarageNotFound, $"Garage {garageId} was not found.");
            }

            return garage.TryReleaseNextCar();
        }

        /// <summary>Validates a transfer without changing garage or transfer state.</summary>
        public DomainResult CanBeginTransfer(int sourceGarageId, int destinationGarageId)
        {
            var validation = ValidateTransferConditions(sourceGarageId, destinationGarageId,
                out _, out _);
            return validation;
        }

        /// <summary>Validates and starts one transfer using its fixed authored route.</summary>
        public DomainResult<TransferSnapshot> BeginTransfer(int sourceGarageId, int destinationGarageId)
        {
            var validation = ValidateTransferConditions(sourceGarageId, destinationGarageId,
                out var source, out var route);
            if (!validation.IsSuccess)
            {
                return DomainResult<TransferSnapshot>.Failure(validation.Error.Code, validation.Error.Message);
            }

            var sourceState = source.State;
            var sourceAssignedColor = source.AssignedColor;
            var operationId = new TransferOperationId(Guid.NewGuid());
            var release = source.TryReleaseNextCar();
            if (!release.IsSuccess)
            {
                return DomainResult<TransferSnapshot>.Failure(release.Error.Code, release.Error.Message);
            }

            _activeTransfer = new ActiveTransferState(operationId, release.Value, sourceGarageId, 0,
                sourceState, sourceAssignedColor, destinationGarageId, route);
            return DomainResult<TransferSnapshot>.Success(_activeTransfer.Capture());
        }

        private DomainResult ValidateTransferConditions(int sourceGarageId, int destinationGarageId,
            out Garage source, out FixedRoute route)
        {
            source = null;
            route = null;

            if (_activeTransfer != null)
            {
                return DomainResult.Failure(DomainErrorCode.TransferInProgress,
                    "Only one transfer can be active at a time.");
            }

            if (!_garagesById.TryGetValue(sourceGarageId, out source))
            {
                return DomainResult.Failure(DomainErrorCode.GarageNotFound,
                    $"Source garage {sourceGarageId} was not found.");
            }

            if (!_garagesById.TryGetValue(destinationGarageId, out var destination))
            {
                return DomainResult.Failure(DomainErrorCode.GarageNotFound,
                    $"Destination garage {destinationGarageId} was not found.");
            }

            if (sourceGarageId == destinationGarageId)
            {
                return DomainResult.Failure(DomainErrorCode.InvalidTransfer,
                    "Source and destination garages must be different.");
            }

            if (_roadNetwork == null)
            {
                return DomainResult.Failure(DomainErrorCode.InvalidRoadConfiguration,
                    "This board has no authored road network.");
            }

            if (source.State == GarageState.Completed)
            {
                return DomainResult.Failure(DomainErrorCode.GarageCompleted,
                    $"Completed garage {sourceGarageId} cannot release cars.");
            }

            if (source.State == GarageState.Locked)
            {
                return DomainResult.Failure(DomainErrorCode.UnsupportedGarageState,
                    $"Locked garage {sourceGarageId} is unsupported.");
            }

            var car = source.NextCarToExit;
            if (car == null)
            {
                return DomainResult.Failure(DomainErrorCode.GarageEmpty,
                    $"Source garage {sourceGarageId} is empty.");
            }

            var destinationValidation = destination.CanReceive(car);
            if (!destinationValidation.IsSuccess)
            {
                return DomainResult.Failure(destinationValidation.Error.Code,
                    destinationValidation.Error.Message);
            }

            var reservedCapacity = _activeTransfer != null &&
                _activeTransfer.DestinationGarageId == destinationGarageId ? 1 : 0;
            if (destination.Cars.Count + reservedCapacity >= destination.Capacity)
            {
                return DomainResult.Failure(DomainErrorCode.GarageFull,
                    $"Destination garage {destinationGarageId} has no unreserved capacity.");
            }

            if (!_roadNetwork.TryGetRoute(sourceGarageId, destinationGarageId, out route))
            {
                return DomainResult.Failure(DomainErrorCode.NoConfiguredRoute,
                    $"No fixed authored route is configured from garage {sourceGarageId} to garage {destinationGarageId}.");
            }

            var routeValidation = ValidateRouteAvailability(route);
            if (!routeValidation.IsSuccess)
            {
                return routeValidation;
            }

            return DomainResult.Success();
        }

        /// <summary>Commits the in-transit car at the destination's far end.</summary>
        public DomainResult CompleteTransfer(TransferOperationId operationId)
        {
            var activeValidation = ValidateActiveOperation(operationId);
            if (!activeValidation.IsSuccess) return activeValidation;

            var transfer = _activeTransfer;
            var destination = _garagesById[transfer.DestinationGarageId];
            if (destination.Cars.Count + 1 > destination.Capacity)
            {
                return DomainResult.Failure(DomainErrorCode.GarageFull,
                    $"Destination garage {transfer.DestinationGarageId} no longer has reserved capacity.");
            }

            var receiveValidation = destination.CanReceive(transfer.Car);
            if (!receiveValidation.IsSuccess)
            {
                return receiveValidation;
            }

            var receive = destination.TryReceive(transfer.Car);
            if (!receive.IsSuccess) return receive;

            _activeTransfer = null;
            return DomainResult.Success();
        }

        /// <summary>Restores the in-transit car to its original source position and state.</summary>
        public DomainResult CancelTransfer(TransferOperationId operationId)
        {
            var activeValidation = ValidateActiveOperation(operationId);
            if (!activeValidation.IsSuccess) return activeValidation;

            var transfer = _activeTransfer;
            var source = _garagesById[transfer.SourceGarageId];
            var restore = source.RestoreTransferredCar(transfer.Car, transfer.SourceQueueIndex,
                transfer.SourceState, transfer.SourceAssignedColor);
            if (!restore.IsSuccess) return restore;

            _activeTransfer = null;
            return DomainResult.Success();
        }

        /// <summary>Reconstructs the original board with no active transfer or capacity reservation.</summary>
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

            return new BoardState(garages, order, InitialSnapshot, _roadNetwork);
        }

        private DomainResult ValidateRouteAvailability(FixedRoute route)
        {
            for (var i = 0; i < route.OrderedSegmentIds.Count; i++)
            {
                var segmentId = route.OrderedSegmentIds[i];
                if (!_roadNetwork.TryGetSegment(segmentId, out var segment))
                {
                    return DomainResult.Failure(DomainErrorCode.InvalidRoute,
                        $"Fixed route references missing segment {segmentId}.");
                }

                if (segment.IsBlocked)
                {
                    return DomainResult.Failure(DomainErrorCode.RoadBlocked,
                        $"Road segment {segmentId} is blocked.");
                }

                if (_roadNetwork.TryGetGateForSegment(segmentId, out var gate) &&
                    _garagesById[gate.UnlockGarageId].State != GarageState.Completed)
                {
                    return DomainResult.Failure(DomainErrorCode.RoadBlocked,
                        $"Traffic gate {gate.GateId} blocks road segment {segmentId} until garage {gate.UnlockGarageId} is Completed.");
                }
            }

            return DomainResult.Success();
        }

        private DomainResult ValidateActiveOperation(TransferOperationId operationId)
        {
            if (_activeTransfer == null)
            {
                return DomainResult.Failure(DomainErrorCode.NoActiveTransfer, "There is no active transfer to resolve.");
            }

            if (_activeTransfer.OperationId != operationId)
            {
                return DomainResult.Failure(DomainErrorCode.StaleOperationId,
                    "The operation ID does not match the active transfer.");
            }

            return DomainResult.Success();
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

            return _activeTransfer != null && _activeTransfer.Car.Id == carId;
        }

        private sealed class ActiveTransferState
        {
            public ActiveTransferState(TransferOperationId operationId, Car car, int sourceGarageId,
                int sourceQueueIndex, GarageState sourceState, CarColor? sourceAssignedColor,
                int destinationGarageId, FixedRoute route)
            {
                OperationId = operationId;
                Car = new Car(car.Id, car.Color);
                SourceGarageId = sourceGarageId;
                SourceQueueIndex = sourceQueueIndex;
                SourceState = sourceState;
                SourceAssignedColor = sourceAssignedColor;
                DestinationGarageId = destinationGarageId;
                Route = route;
            }

            public TransferOperationId OperationId { get; }
            public Car Car { get; }
            public int SourceGarageId { get; }
            public int SourceQueueIndex { get; }
            public GarageState SourceState { get; }
            public CarColor? SourceAssignedColor { get; }
            public int DestinationGarageId { get; }
            public FixedRoute Route { get; }

            public TransferSnapshot Capture() => new TransferSnapshot(OperationId, Car, SourceGarageId,
                SourceQueueIndex, SourceState, SourceAssignedColor, DestinationGarageId, Route);
        }
    }
}
