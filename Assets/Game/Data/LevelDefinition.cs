using System;
using System.Collections.Generic;
using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Data
{
    [Serializable]
    public sealed class LevelCarData
    {
        [SerializeField] private int _id;
        [SerializeField] private CarColor _color;

        public LevelCarData(int id, CarColor color) { _id = id; _color = color; }
        public int Id => _id;
        public CarColor Color => _color;
        internal Car ToRuntime() => new Car(_id, _color);
    }

    [Serializable]
    public sealed class LevelGarageData
    {
        [SerializeField] private int _garageId;
        [SerializeField] private int _capacity;
        [SerializeField] private GarageState _initialState;
        [SerializeField] private bool _hasAssignedColor;
        [SerializeField] private CarColor _assignedColor;
        [SerializeField] private LevelCarData[] _initialCars = Array.Empty<LevelCarData>();

        public LevelGarageData(int garageId, int capacity, GarageState initialState,
            CarColor? assignedColor, IEnumerable<LevelCarData> initialCars)
        {
            _garageId = garageId;
            _capacity = capacity;
            _initialState = initialState;
            _hasAssignedColor = assignedColor.HasValue;
            _assignedColor = assignedColor.GetValueOrDefault();
            _initialCars = Copy(initialCars);
        }

        public int GarageId => _garageId;
        public int Capacity => _capacity;
        public GarageState InitialState => _initialState;
        public CarColor? AssignedColor => _hasAssignedColor ? _assignedColor : (CarColor?)null;
        public IReadOnlyList<LevelCarData> InitialCars => ReadOnly(_initialCars);

        internal GarageConfiguration ToRuntime()
        {
            var cars = new List<Car>(_initialCars == null ? 0 : _initialCars.Length);
            if (_initialCars != null)
                for (var i = 0; i < _initialCars.Length; i++)
                    cars.Add(_initialCars[i] == null ? null : _initialCars[i].ToRuntime());
            return new GarageConfiguration(_garageId, _capacity, _initialState, AssignedColor, cars);
        }

        private static LevelCarData[] Copy(IEnumerable<LevelCarData> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            return new List<LevelCarData>(values).ToArray();
        }

        private static IReadOnlyList<LevelCarData> ReadOnly(LevelCarData[] values) =>
            Array.AsReadOnly(values ?? Array.Empty<LevelCarData>());
    }

    [Serializable]
    public sealed class LevelRoadNodeData
    {
        [SerializeField] private int _id;
        public LevelRoadNodeData(int id) { _id = id; }
        public int Id => _id;
        internal RoadNode ToRuntime() => new RoadNode(_id);
    }

    [Serializable]
    public sealed class LevelRoadSegmentData
    {
        [SerializeField] private int _id;
        [SerializeField] private int _fromNodeId;
        [SerializeField] private int _toNodeId;
        [SerializeField] private bool _isBlocked;

        public LevelRoadSegmentData(int id, int fromNodeId, int toNodeId, bool isBlocked = false)
        { _id = id; _fromNodeId = fromNodeId; _toNodeId = toNodeId; _isBlocked = isBlocked; }
        public int Id => _id;
        public int FromNodeId => _fromNodeId;
        public int ToNodeId => _toNodeId;
        public bool IsBlocked => _isBlocked;
        internal RoadSegment ToRuntime() => new RoadSegment(_id, _fromNodeId, _toNodeId, _isBlocked);
    }

    [Serializable]
    public sealed class LevelGarageConnectionData
    {
        [SerializeField] private int _garageId;
        [SerializeField] private int[] _entryNodeIds = Array.Empty<int>();
        [SerializeField] private int[] _exitNodeIds = Array.Empty<int>();

        public LevelGarageConnectionData(int garageId, IEnumerable<int> entryNodeIds, IEnumerable<int> exitNodeIds)
        {
            _garageId = garageId;
            _entryNodeIds = Copy(entryNodeIds);
            _exitNodeIds = Copy(exitNodeIds);
        }

        public int GarageId => _garageId;
        public IReadOnlyList<int> EntryNodeIds => ReadOnly(_entryNodeIds);
        public IReadOnlyList<int> ExitNodeIds => ReadOnly(_exitNodeIds);
        internal GarageRoadConnection ToRuntime() => new GarageRoadConnection(_garageId, EntryNodeIds, ExitNodeIds);

        private static int[] Copy(IEnumerable<int> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            return new List<int>(values).ToArray();
        }

        private static IReadOnlyList<int> ReadOnly(int[] values) => Array.AsReadOnly(values ?? Array.Empty<int>());
    }

    [Serializable]
    public sealed class LevelRouteData
    {
        [SerializeField] private int _sourceGarageId;
        [SerializeField] private int _destinationGarageId;
        [SerializeField] private int[] _orderedNodeIds = Array.Empty<int>();
        [SerializeField] private int[] _orderedSegmentIds = Array.Empty<int>();

        public LevelRouteData(int sourceGarageId, int destinationGarageId,
            IEnumerable<int> orderedNodeIds, IEnumerable<int> orderedSegmentIds)
        {
            _sourceGarageId = sourceGarageId;
            _destinationGarageId = destinationGarageId;
            _orderedNodeIds = Copy(orderedNodeIds);
            _orderedSegmentIds = Copy(orderedSegmentIds);
        }

        public int SourceGarageId => _sourceGarageId;
        public int DestinationGarageId => _destinationGarageId;
        public IReadOnlyList<int> OrderedNodeIds => ReadOnly(_orderedNodeIds);
        public IReadOnlyList<int> OrderedSegmentIds => ReadOnly(_orderedSegmentIds);
        internal FixedRoute ToRuntime() => new FixedRoute(_sourceGarageId, _destinationGarageId,
            OrderedNodeIds, OrderedSegmentIds);

        private static int[] Copy(IEnumerable<int> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            return new List<int>(values).ToArray();
        }

        private static IReadOnlyList<int> ReadOnly(int[] values) => Array.AsReadOnly(values ?? Array.Empty<int>());
    }

    [Serializable]
    public sealed class LevelTrafficGateData
    {
        [SerializeField] private int _gateId;
        [SerializeField] private int _segmentId;
        [SerializeField] private int _unlockGarageId;

        public LevelTrafficGateData(int gateId, int segmentId, int unlockGarageId)
        { _gateId = gateId; _segmentId = segmentId; _unlockGarageId = unlockGarageId; }
        public int GateId => _gateId;
        public int SegmentId => _segmentId;
        public int UnlockGarageId => _unlockGarageId;
        internal TrafficGateConfiguration ToRuntime() => new TrafficGateConfiguration(_gateId, _segmentId, _unlockGarageId);
    }

    [Serializable]
    public sealed class LevelGoalData
    {
        [SerializeField] private int _garageId;
        [SerializeField] private CarColor _color;
        [SerializeField] private int _capacity;

        public LevelGoalData(int garageId, CarColor color, int capacity)
        { _garageId = garageId; _color = color; _capacity = capacity; }
        public int GarageId => _garageId;
        public CarColor Color => _color;
        public int Capacity => _capacity;
    }

    [Serializable]
    public sealed class LevelTransferStepData
    {
        [SerializeField] private int _sourceGarageId;
        [SerializeField] private int _destinationGarageId;
        [SerializeField] private int _expectedCarId;

        public LevelTransferStepData(int sourceGarageId, int destinationGarageId, int expectedCarId)
        { _sourceGarageId = sourceGarageId; _destinationGarageId = destinationGarageId; _expectedCarId = expectedCarId; }
        public int SourceGarageId => _sourceGarageId;
        public int DestinationGarageId => _destinationGarageId;
        public int ExpectedCarId => _expectedCarId;
    }

    /// <summary>Authored immutable level content converted into validated Domain runtime state.</summary>
    [CreateAssetMenu(menuName = "Garage Sort/Level Definition", fileName = "LevelDefinition")]
    public sealed class LevelDefinition : ScriptableObject
    {
        [SerializeField] private int _levelId;
        [SerializeField] private string _displayName;
        [SerializeField, TextArea] private string _intendedDifficulty;
        [SerializeField, TextArea] private string _teaches;
        [SerializeField] private CarColor[] _colors = Array.Empty<CarColor>();
        [SerializeField] private LevelGarageData[] _garages = Array.Empty<LevelGarageData>();
        [SerializeField] private LevelRoadNodeData[] _roadNodes = Array.Empty<LevelRoadNodeData>();
        [SerializeField] private LevelRoadSegmentData[] _roadSegments = Array.Empty<LevelRoadSegmentData>();
        [SerializeField] private LevelGarageConnectionData[] _garageConnections = Array.Empty<LevelGarageConnectionData>();
        [SerializeField] private LevelRouteData[] _routes = Array.Empty<LevelRouteData>();
        [SerializeField] private LevelTrafficGateData[] _trafficGates = Array.Empty<LevelTrafficGateData>();
        [SerializeField] private LevelGoalData[] _goals = Array.Empty<LevelGoalData>();
        [SerializeField] private LevelTransferStepData[] _winningTransfers = Array.Empty<LevelTransferStepData>();

        public int LevelId => _levelId;
        public string DisplayName => _displayName;
        public string IntendedDifficulty => _intendedDifficulty;
        public string Teaches => _teaches;
        public int ColorCount => _colors == null ? 0 : _colors.Length;
        public int GarageCount => _garages == null ? 0 : _garages.Length;
        public int CarCount
        {
            get
            {
                var count = 0;
                if (_garages != null)
                    for (var i = 0; i < _garages.Length; i++)
                        if (_garages[i] != null) count += _garages[i].InitialCars.Count;
                return count;
            }
        }
        public int RoadNodeCount => _roadNodes == null ? 0 : _roadNodes.Length;
        public int RoadSegmentCount => _roadSegments == null ? 0 : _roadSegments.Length;
        public int RouteCount => _routes == null ? 0 : _routes.Length;
        public int TrafficGateCount => _trafficGates == null ? 0 : _trafficGates.Length;
        public int WinningTransferCount => _winningTransfers == null ? 0 : _winningTransfers.Length;
        public IReadOnlyList<CarColor> Colors => Array.AsReadOnly(_colors ?? Array.Empty<CarColor>());
        public IReadOnlyList<LevelGarageData> Garages => Array.AsReadOnly(_garages ?? Array.Empty<LevelGarageData>());
        public IReadOnlyList<LevelRoadNodeData> RoadNodes => Array.AsReadOnly(_roadNodes ?? Array.Empty<LevelRoadNodeData>());
        public IReadOnlyList<LevelRoadSegmentData> RoadSegments => Array.AsReadOnly(_roadSegments ?? Array.Empty<LevelRoadSegmentData>());
        public IReadOnlyList<LevelGarageConnectionData> GarageConnections => Array.AsReadOnly(_garageConnections ?? Array.Empty<LevelGarageConnectionData>());
        public IReadOnlyList<LevelRouteData> Routes => Array.AsReadOnly(_routes ?? Array.Empty<LevelRouteData>());
        public IReadOnlyList<LevelTrafficGateData> TrafficGates => Array.AsReadOnly(_trafficGates ?? Array.Empty<LevelTrafficGateData>());
        public IReadOnlyList<LevelGoalData> Goals => Array.AsReadOnly(_goals ?? Array.Empty<LevelGoalData>());
        public IReadOnlyList<LevelTransferStepData> WinningTransfers => Array.AsReadOnly(_winningTransfers ?? Array.Empty<LevelTransferStepData>());

        /// <summary>Validates authored content and creates a fresh Domain board without mutating this asset.</summary>
        public DomainResult<BoardState> BuildRuntimeBoard()
        {
            var metadataValidation = ValidateMetadataAndGoals();
            if (!metadataValidation.IsSuccess)
                return DomainResult<BoardState>.Failure(metadataValidation.Error.Code, metadataValidation.Error.Message);

            var configurations = new List<GarageConfiguration>(_garages.Length);
            var allCarIds = new HashSet<int>();
            var colorCounts = new Dictionary<CarColor, int>();
            for (var i = 0; i < _garages.Length; i++)
            {
                var garage = _garages[i];
                if (garage == null) return Invalid(DomainErrorCode.InvalidConfiguration, "Level contains a null garage definition.");
                if (garage.GarageId <= 0)
                    return Invalid(DomainErrorCode.InvalidConfiguration, $"Garage ID {garage.GarageId} must be greater than zero.");
                var configuration = garage.ToRuntime();
                var garageValidation = configuration.Validate();
                if (!garageValidation.IsSuccess)
                    return Invalid(garageValidation.Error.Code, garageValidation.Error.Message);
                for (var carIndex = 0; carIndex < garage.InitialCars.Count; carIndex++)
                {
                    var car = garage.InitialCars[carIndex];
                    if (car == null) return Invalid(DomainErrorCode.InvalidCar, $"Garage {garage.GarageId} contains a null car entry.");
                    if (car.Id <= 0)
                        return Invalid(DomainErrorCode.InvalidCar, $"Car ID {car.Id} must be greater than zero.");
                    if (!allCarIds.Add(car.Id))
                        return Invalid(DomainErrorCode.DuplicateCarId, $"Car ID {car.Id} appears more than once in the level.");
                    if (!ContainsColor(car.Color))
                        return Invalid(DomainErrorCode.InvalidCarColor, $"Car {car.Id} uses color {car.Color}, which is not listed for this level.");
                    colorCounts.TryGetValue(car.Color, out var count);
                    colorCounts[car.Color] = count + 1;
                }
                configurations.Add(configuration);
            }

            var nodeObjects = new List<RoadNode>(_roadNodes.Length);
            for (var i = 0; i < _roadNodes.Length; i++)
            {
                if (_roadNodes[i] == null) return Invalid(DomainErrorCode.InvalidRoadConfiguration, "Road graph contains a null node entry.");
                if (_roadNodes[i].Id <= 0)
                    return Invalid(DomainErrorCode.InvalidRoadConfiguration, $"Road node ID {_roadNodes[i].Id} must be greater than zero.");
                nodeObjects.Add(_roadNodes[i].ToRuntime());
            }

            var segmentObjects = new List<RoadSegment>(_roadSegments.Length);
            for (var i = 0; i < _roadSegments.Length; i++)
            {
                if (_roadSegments[i] == null) return Invalid(DomainErrorCode.InvalidRoadConfiguration, "Road graph contains a null segment entry.");
                if (_roadSegments[i].Id <= 0 || _roadSegments[i].FromNodeId <= 0 || _roadSegments[i].ToNodeId <= 0)
                    return Invalid(DomainErrorCode.InvalidRoadConfiguration, $"Road segment {_roadSegments[i].Id} and its endpoint node IDs must be greater than zero.");
                segmentObjects.Add(_roadSegments[i].ToRuntime());
            }

            var graphResult = RoadGraph.Create(nodeObjects, segmentObjects);
            if (!graphResult.IsSuccess)
                return Invalid(graphResult.Error.Code, graphResult.Error.Message);

            var connectionObjects = new List<GarageRoadConnection>(_garageConnections.Length);
            for (var i = 0; i < _garageConnections.Length; i++)
            {
                if (_garageConnections[i] == null) return Invalid(DomainErrorCode.InvalidRoadConfiguration, "Garage connections contain a null entry.");
                if (_garageConnections[i].GarageId <= 0)
                    return Invalid(DomainErrorCode.InvalidRoadConfiguration, $"Garage connection ID {_garageConnections[i].GarageId} must be greater than zero.");
                connectionObjects.Add(_garageConnections[i].ToRuntime());
            }

            var routeObjects = new List<FixedRoute>(_routes.Length);
            var routeKeys = new HashSet<ulong>();
            for (var i = 0; i < _routes.Length; i++)
            {
                if (_routes[i] == null) return Invalid(DomainErrorCode.InvalidRoute, "Fixed route list contains a null entry.");
                var route = _routes[i].ToRuntime();
                if (route.SourceGarageId <= 0 || route.DestinationGarageId <= 0)
                    return Invalid(DomainErrorCode.InvalidRoute, "Fixed route garage IDs must be greater than zero.");
                if (!routeKeys.Add(PairKey(route.SourceGarageId, route.DestinationGarageId)))
                    return Invalid(DomainErrorCode.InvalidRoute, $"Route pair {route.SourceGarageId}->{route.DestinationGarageId} is duplicated.");
                routeObjects.Add(route);
            }

            var expectedRouteCount = configurations.Count * (configurations.Count - 1);
            if (routeObjects.Count != expectedRouteCount)
                return Invalid(DomainErrorCode.InvalidRoute,
                    $"Level {LevelId} must author one fixed route for every ordered pair of distinct garages ({expectedRouteCount} routes expected, {_routes.Length} found).");
            for (var sourceIndex = 0; sourceIndex < configurations.Count; sourceIndex++)
                for (var destinationIndex = 0; destinationIndex < configurations.Count; destinationIndex++)
                    if (sourceIndex != destinationIndex && !routeKeys.Contains(PairKey(
                            configurations[sourceIndex].GarageId, configurations[destinationIndex].GarageId)))
                        return Invalid(DomainErrorCode.InvalidRoute,
                            $"Level {LevelId} is missing a fixed route from garage {configurations[sourceIndex].GarageId} to garage {configurations[destinationIndex].GarageId}.");

            var gateObjects = new List<TrafficGateConfiguration>(_trafficGates.Length);
            for (var i = 0; i < _trafficGates.Length; i++)
            {
                if (_trafficGates[i] == null) return Invalid(DomainErrorCode.InvalidRoadConfiguration, "Traffic gate list contains a null entry.");
                if (_trafficGates[i].GateId <= 0)
                    return Invalid(DomainErrorCode.InvalidRoadConfiguration, $"Traffic gate ID {_trafficGates[i].GateId} must be greater than zero.");
                gateObjects.Add(_trafficGates[i].ToRuntime());
            }

            var networkResult = RoadNetwork.Create(graphResult.Value, connectionObjects, routeObjects, gateObjects);
            if (!networkResult.IsSuccess)
                return Invalid(networkResult.Error.Code, networkResult.Error.Message);

            var boardResult = BoardState.Create(configurations, networkResult.Value);
            if (!boardResult.IsSuccess)
                return Invalid(boardResult.Error.Code, boardResult.Error.Message);

            var goalValidation = ValidateGoalsAndSolutionReferences(allCarIds, colorCounts, routeKeys);
            if (!goalValidation.IsSuccess)
                return DomainResult<BoardState>.Failure(goalValidation.Error.Code, goalValidation.Error.Message);

            return boardResult;
        }

        private DomainResult ValidateMetadataAndGoals()
        {
            if (_levelId <= 0 || string.IsNullOrWhiteSpace(_displayName))
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, "A level must have a positive ID and a display name.");
            if (_colors == null || _colors.Length == 0 || _garages == null || _garages.Length == 0 ||
                _roadNodes == null || _roadNodes.Length == 0 || _roadSegments == null || _garageConnections == null ||
                _routes == null || _trafficGates == null || _goals == null || _winningTransfers == null)
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, $"Level {LevelId} has a missing required data collection.");

            var colorSet = new HashSet<CarColor>();
            for (var i = 0; i < _colors.Length; i++)
                if (!Enum.IsDefined(typeof(CarColor), _colors[i]) || !colorSet.Add(_colors[i]))
                    return DomainResult.Failure(DomainErrorCode.InvalidCarColor, $"Level {LevelId} has an invalid or duplicate target color.");

            if (_goals.Length != _colors.Length)
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, $"Level {LevelId} must have one completion goal per listed color.");

            return DomainResult.Success();
        }

        private DomainResult ValidateGoalsAndSolutionReferences(HashSet<int> allCarIds,
            Dictionary<CarColor, int> colorCounts, HashSet<ulong> routeKeys)
        {
            var garageById = new Dictionary<int, LevelGarageData>();
            for (var i = 0; i < _garages.Length; i++)
            {
                if (_garages[i] == null) return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, "Level contains a null garage definition.");
                if (!garageById.ContainsKey(_garages[i].GarageId)) garageById.Add(_garages[i].GarageId, _garages[i]);
            }

            var goalGarageIds = new HashSet<int>();
            var goalColors = new HashSet<CarColor>();
            for (var i = 0; i < _goals.Length; i++)
            {
                var goal = _goals[i];
                if (goal == null) return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, "Level goals contain a null entry.");
                if (!Enum.IsDefined(typeof(CarColor), goal.Color) || !ContainsColor(goal.Color) ||
                    !goalGarageIds.Add(goal.GarageId) || !goalColors.Add(goal.Color))
                    return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, $"Level goal for garage {goal.GarageId} has a duplicate/invalid garage or color.");
                if (!garageById.TryGetValue(goal.GarageId, out var goalGarage))
                    return DomainResult.Failure(DomainErrorCode.GarageNotFound, $"Level goal references missing garage {goal.GarageId}.");
                if (goalGarage.InitialState != GarageState.Empty || goalGarage.InitialCars.Count != 0 || goalGarage.AssignedColor.HasValue)
                    return DomainResult.Failure(DomainErrorCode.InvalidInitialState, $"Goal garage {goal.GarageId} must start Empty with no cars and no assigned color.");
                if (goal.Capacity <= 0 || goal.Capacity != goalGarage.Capacity)
                    return DomainResult.Failure(DomainErrorCode.InvalidCapacity, $"Goal garage {goal.GarageId} capacity must match its positive runtime capacity.");
                colorCounts.TryGetValue(goal.Color, out var availableCars);
                if (availableCars != goal.Capacity)
                    return DomainResult.Failure(DomainErrorCode.InvalidConfiguration,
                        $"Level {LevelId} has {availableCars} {goal.Color} cars for a goal requiring {goal.Capacity}.");
            }

            if (goalColors.Count != _colors.Length)
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, $"Level {LevelId} does not have a completion goal for every listed color.");

            if (_winningTransfers.Length != allCarIds.Count)
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration,
                    $"Level {LevelId} winning sequence must transfer each initially authored car exactly once.");

            var transferredCarIds = new HashSet<int>();
            for (var i = 0; i < _winningTransfers.Length; i++)
            {
                var step = _winningTransfers[i];
                if (step == null) return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, "Winning sequence contains a null transfer step.");
                if (!garageById.ContainsKey(step.SourceGarageId) || !garageById.ContainsKey(step.DestinationGarageId) ||
                    step.SourceGarageId == step.DestinationGarageId)
                    return DomainResult.Failure(DomainErrorCode.InvalidTransfer, $"Winning transfer {i} references invalid source/destination garages.");
                if (!allCarIds.Contains(step.ExpectedCarId) || !transferredCarIds.Add(step.ExpectedCarId))
                    return DomainResult.Failure(DomainErrorCode.InvalidTransfer, $"Winning transfer {i} references an unknown or duplicate car ID {step.ExpectedCarId}.");
                if (!routeKeys.Contains(PairKey(step.SourceGarageId, step.DestinationGarageId)))
                    return DomainResult.Failure(DomainErrorCode.NoConfiguredRoute,
                        $"Winning transfer {i} has no fixed route from garage {step.SourceGarageId} to garage {step.DestinationGarageId}.");
            }

            return DomainResult.Success();
        }

        private static ulong PairKey(int sourceGarageId, int destinationGarageId) =>
            ((ulong)(uint)sourceGarageId << 32) | (uint)destinationGarageId;

        private bool ContainsColor(CarColor color)
        {
            if (_colors == null) return false;
            for (var i = 0; i < _colors.Length; i++)
                if (_colors[i] == color) return true;
            return false;
        }

        private static DomainResult<BoardState> Invalid(DomainErrorCode code, string message) =>
            DomainResult<BoardState>.Failure(code, message);
    }
}
