using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Immutable garage endpoint bindings, authored routes, and gate definitions.</summary>
    public sealed class RoadNetwork
    {
        private readonly Dictionary<int, GarageRoadConnection> _connectionsByGarageId;
        private readonly Dictionary<ulong, FixedRoute> _routesByPair;
        private readonly Dictionary<int, TrafficGateConfiguration> _gatesById;
        private readonly Dictionary<int, TrafficGateConfiguration> _gatesBySegmentId;
        private readonly ReadOnlyCollection<GarageRoadConnection> _connections;
        private readonly ReadOnlyCollection<FixedRoute> _routes;
        private readonly ReadOnlyCollection<TrafficGateConfiguration> _gates;

        private RoadNetwork(RoadGraph graph, Dictionary<int, GarageRoadConnection> connectionsByGarageId,
            Dictionary<ulong, FixedRoute> routesByPair, Dictionary<int, TrafficGateConfiguration> gatesById,
            Dictionary<int, TrafficGateConfiguration> gatesBySegmentId, List<GarageRoadConnection> connections,
            List<FixedRoute> routes, List<TrafficGateConfiguration> gates)
        {
            Graph = graph;
            _connectionsByGarageId = connectionsByGarageId;
            _routesByPair = routesByPair;
            _gatesById = gatesById;
            _gatesBySegmentId = gatesBySegmentId;
            _connections = connections.AsReadOnly();
            _routes = routes.AsReadOnly();
            _gates = gates.AsReadOnly();
        }

        public RoadGraph Graph { get; }
        public IReadOnlyList<GarageRoadConnection> GarageConnections => _connections;
        public IReadOnlyList<FixedRoute> Routes => _routes;
        public IReadOnlyList<TrafficGateConfiguration> Gates => _gates;

        public static DomainResult<RoadNetwork> Create(RoadGraph graph,
            IEnumerable<GarageRoadConnection> garageConnections,
            IEnumerable<FixedRoute> fixedRoutes,
            IEnumerable<TrafficGateConfiguration> trafficGates)
        {
            if (graph == null || garageConnections == null || fixedRoutes == null || trafficGates == null)
            {
                return InvalidRoad("Road graph, garage connections, routes, and gates cannot be null.");
            }

            var connectionMap = new Dictionary<int, GarageRoadConnection>();
            var connectionList = new List<GarageRoadConnection>();
            foreach (var connection in garageConnections)
            {
                if (connection == null) return InvalidRoad("Garage road connections cannot contain null entries.");
                if (connectionMap.ContainsKey(connection.GarageId))
                    return InvalidRoad($"Garage {connection.GarageId} has more than one direct road connection record.");
                if (connection.EntryNodeIds.Count == 0 || connection.ExitNodeIds.Count == 0)
                    return InvalidRoad($"Garage {connection.GarageId} must connect directly to at least one entry and one exit road node.");
                for (var i = 0; i < connection.EntryNodeIds.Count; i++)
                    if (!graph.HasNode(connection.EntryNodeIds[i]))
                        return InvalidRoad($"Garage {connection.GarageId} references missing entry road node {connection.EntryNodeIds[i]}.");
                for (var i = 0; i < connection.ExitNodeIds.Count; i++)
                    if (!graph.HasNode(connection.ExitNodeIds[i]))
                        return InvalidRoad($"Garage {connection.GarageId} references missing exit road node {connection.ExitNodeIds[i]}.");
                connectionMap.Add(connection.GarageId, connection);
                connectionList.Add(connection);
            }

            var routeMap = new Dictionary<ulong, FixedRoute>();
            var routeList = new List<FixedRoute>();
            foreach (var route in fixedRoutes)
            {
                if (route == null) return InvalidRoute("Fixed routes cannot contain null entries.");
                if (route.SourceGarageId == route.DestinationGarageId)
                    return InvalidRoute($"Fixed route for garage {route.SourceGarageId} cannot return to the same garage.");
                if (!connectionMap.TryGetValue(route.SourceGarageId, out var sourceConnection) ||
                    !connectionMap.TryGetValue(route.DestinationGarageId, out var destinationConnection))
                    return InvalidRoute($"Fixed route {route.SourceGarageId}->{route.DestinationGarageId} references a garage without a direct road connection.");
                if (route.OrderedNodeIds.Count < 2 || route.OrderedSegmentIds.Count != route.OrderedNodeIds.Count - 1)
                    return InvalidRoute($"Fixed route {route.SourceGarageId}->{route.DestinationGarageId} must contain at least one directed segment and one fewer segment than nodes.");
                if (!sourceConnection.HasExitNode(route.OrderedNodeIds[0]) ||
                    !destinationConnection.HasEntryNode(route.OrderedNodeIds[route.OrderedNodeIds.Count - 1]))
                    return InvalidRoute($"Fixed route {route.SourceGarageId}->{route.DestinationGarageId} does not start at the source exit node and end at the destination entry node.");

                for (var i = 0; i < route.OrderedNodeIds.Count; i++)
                {
                    if (!graph.HasNode(route.OrderedNodeIds[i]))
                        return InvalidRoute($"Fixed route {route.SourceGarageId}->{route.DestinationGarageId} references missing node {route.OrderedNodeIds[i]}.");
                }

                for (var i = 0; i < route.OrderedSegmentIds.Count; i++)
                {
                    if (!graph.TryGetSegment(route.OrderedSegmentIds[i], out var segment))
                        return InvalidRoute($"Fixed route {route.SourceGarageId}->{route.DestinationGarageId} references missing segment {route.OrderedSegmentIds[i]}.");
                    if (segment.FromNodeId != route.OrderedNodeIds[i] || segment.ToNodeId != route.OrderedNodeIds[i + 1])
                        return InvalidRoute($"Fixed route {route.SourceGarageId}->{route.DestinationGarageId} segment {segment.Id} does not connect consecutive nodes in the authored direction.");
                }

                var pairKey = PairKey(route.SourceGarageId, route.DestinationGarageId);
                if (routeMap.ContainsKey(pairKey))
                    return InvalidRoute($"Fixed route {route.SourceGarageId}->{route.DestinationGarageId} is duplicated.");
                routeMap.Add(pairKey, route);
                routeList.Add(route);
            }

            var gateMap = new Dictionary<int, TrafficGateConfiguration>();
            var gatesBySegment = new Dictionary<int, TrafficGateConfiguration>();
            var gateList = new List<TrafficGateConfiguration>();
            foreach (var gate in trafficGates)
            {
                if (gate == null) return InvalidRoad("Traffic gate definitions cannot contain null entries.");
                if (gateMap.ContainsKey(gate.GateId)) return InvalidRoad($"Traffic gate ID {gate.GateId} is duplicated.");
                if (!graph.TryGetSegment(gate.SegmentId, out _))
                    return InvalidRoad($"Traffic gate {gate.GateId} references missing segment {gate.SegmentId}.");
                if (!connectionMap.ContainsKey(gate.UnlockGarageId))
                    return InvalidRoad($"Traffic gate {gate.GateId} references garage {gate.UnlockGarageId} without a direct road connection.");
                if (gatesBySegment.ContainsKey(gate.SegmentId))
                    return InvalidRoad($"Road segment {gate.SegmentId} has more than one Traffic Gate.");
                gateMap.Add(gate.GateId, gate);
                gatesBySegment.Add(gate.SegmentId, gate);
                gateList.Add(gate);
            }

            return DomainResult<RoadNetwork>.Success(new RoadNetwork(graph, connectionMap, routeMap,
                gateMap, gatesBySegment, connectionList, routeList, gateList));
        }

        internal bool HasConnection(int garageId) => _connectionsByGarageId.ContainsKey(garageId);
        internal bool TryGetConnection(int garageId, out GarageRoadConnection connection) =>
            _connectionsByGarageId.TryGetValue(garageId, out connection);
        internal bool TryGetRoute(int sourceGarageId, int destinationGarageId, out FixedRoute route) =>
            _routesByPair.TryGetValue(PairKey(sourceGarageId, destinationGarageId), out route);
        internal bool TryGetGate(int gateId, out TrafficGateConfiguration gate) => _gatesById.TryGetValue(gateId, out gate);
        internal bool TryGetGateForSegment(int segmentId, out TrafficGateConfiguration gate) =>
            _gatesBySegmentId.TryGetValue(segmentId, out gate);
        internal bool TryGetSegment(int segmentId, out RoadSegment segment) => Graph.TryGetSegment(segmentId, out segment);

        private static ulong PairKey(int sourceGarageId, int destinationGarageId) =>
            ((ulong)(uint)sourceGarageId << 32) | (uint)destinationGarageId;

        private static DomainResult<RoadNetwork> InvalidRoad(string message) =>
            DomainResult<RoadNetwork>.Failure(DomainErrorCode.InvalidRoadConfiguration, message);

        private static DomainResult<RoadNetwork> InvalidRoute(string message) =>
            DomainResult<RoadNetwork>.Failure(DomainErrorCode.InvalidRoute, message);
    }
}
