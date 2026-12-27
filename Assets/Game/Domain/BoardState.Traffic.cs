using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    public sealed partial class BoardState
    {
        private sealed class TrafficCar
        {
            public StagedCarSnapshot Release;
            public CirculationItinerary Route;
            public TrafficState State;
            public int RouteIndex;
            public int Progress;
            public long Lap;
            public long ArrivalTick;
            public bool OnLane;
            public bool HasEnteredRoad;
            public long GateOrder;
            public int? GateId;
            public int? Destination;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            public int? LastEncounterGarage;
            public string LastEncounterDecision;
#endif
        }

        private sealed class BoundaryRequest
        {
            public TrafficCar Car;
            public int NextIndex;
            public int NodeId;
            public int Priority;
            public bool Staged;
        }

        private enum BoundaryAction { Wait, ReserveGarage, JoinGate, EnterLane }

        private sealed class BoundaryDecision
        {
            public BoundaryRequest Request;
            public BoundaryAction Action;
            public int? GateId;
            public int? Destination;
        }

        private sealed class JunctionOccupancy
        {
            public TrafficCar Car;
            public int SegmentId;
            public int ClearProgress;
        }

        private struct QueuePosition
        {
            public int Id;
            public int Rank;
        }

        private TrafficConfiguration _trafficConfiguration;
        private Dictionary<int, CirculationItinerary> _itineraries;
        private readonly List<TrafficCar> _trafficCars = new List<TrafficCar>();
        private readonly Dictionary<long, long> _releaseTicks = new Dictionary<long, long>();
        private readonly Dictionary<int, List<JunctionOccupancy>> _junctionOccupancy =
            new Dictionary<int, List<JunctionOccupancy>>();
        private long _nextGateOrder;

        public long TrafficTick { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>On-demand read-only diagnostics. Excluded from non-development players.</summary>
        public string DescribeTraffic()
        {
            var text = new System.Text.StringBuilder();
            foreach (var garage in GetGarages())
                foreach (var car in garage.Cars)
                    text.AppendLine($"Car {car.Id} {car.Color}: garage {garage.GarageId}");
            foreach (var snapshot in GetTrafficCars())
            {
                var car = _trafficCars.Find(c => c.Release.Car.Id == snapshot.Release.Car.Id);
                text.AppendLine($"Car {snapshot.Release.Car.Id} {snapshot.Release.Car.Color}: " +
                    $"origin={snapshot.Release.SourceGarageId} traffic={snapshot.State} " +
                    $"segment={snapshot.SegmentId} position={snapshot.Progress} " +
                    $"route=[{string.Join(",", snapshot.Itinerary?.SegmentIds ?? new int[0])}] " +
                    $"index={snapshot.RouteIndex} lap={snapshot.Lap} " +
                    $"reservation={snapshot.DestinationGarageId} queue={snapshot.WaitingQueueId}/{snapshot.WaitingQueueRank} " +
                    $"lastGarage={car?.LastEncounterGarage} decision={car?.LastEncounterDecision ?? "None"}");
            }
            return text.ToString();
        }
#endif

        /// <summary>Creates a board with validated, authored circulation loops.</summary>
        public static DomainResult<BoardState> CreateWithTraffic(IEnumerable<GarageConfiguration> garages,
            RoadNetwork roads, TrafficConfiguration configuration, IEnumerable<CirculationItinerary> itineraries)
        {
            var board = Create(garages, roads);
            if (!board.IsSuccess) return board;
            if (configuration == null || itineraries == null)
                return DomainResult<BoardState>.Failure(DomainErrorCode.InvalidTrafficConfiguration,
                    "Traffic configuration and circulation itineraries are required.");
            var valid = configuration.Validate(roads);
            if (!valid.IsSuccess) return DomainResult<BoardState>.Failure(valid.Error.Code, valid.Error.Message);
            var ids = new HashSet<int>(board.Value._garageOrder);
            var routes = new Dictionary<int, CirculationItinerary>();
            foreach (var itinerary in itineraries)
            {
                if (itinerary == null || routes.ContainsKey(itinerary.SourceGarageId))
                    return DomainResult<BoardState>.Failure(DomainErrorCode.InvalidTrafficConfiguration,
                        "Circulation itineraries must be non-null and unique by source garage.");
                var result = itinerary.Validate(roads, ids);
                if (!result.IsSuccess) return DomainResult<BoardState>.Failure(result.Error.Code, result.Error.Message);
                routes.Add(itinerary.SourceGarageId, itinerary);
            }
            if (routes.Count != ids.Count)
                return DomainResult<BoardState>.Failure(DomainErrorCode.InvalidTrafficConfiguration,
                    "Every garage requires an authored circulation itinerary.");
            board.Value._trafficConfiguration = configuration;
            board.Value._itineraries = routes;
            return board;
        }

        /// <summary>All traffic-owned cars, including release staging, in release order.</summary>
        public IReadOnlyList<TrafficSnapshot> GetTrafficCars()
        {
            var result = new List<TrafficSnapshot>(_trafficStaging.Count + _trafficCars.Count);
            foreach (var car in _trafficStaging)
            {
                CirculationItinerary route = null;
                if (_itineraries != null) _itineraries.TryGetValue(car.SourceGarageId, out route);
                result.Add(new TrafficSnapshot(car, route, TrafficState.ReleaseStaged, null, 0, 0, 0,
                    null, null, null, null));
            }
            var positions = CaptureQueuePositions();
            foreach (var car in _trafficCars)
            {
                bool queued = positions.TryGetValue(car, out var position);
                result.Add(new TrafficSnapshot(car.Release, car.Route, car.State,
                    car.OnLane ? (int?)car.Route.SegmentIds[car.RouteIndex] : null,
                    car.Progress, car.RouteIndex, car.Lap, car.GateId, car.Destination,
                    queued ? (int?)position.Id : null, queued ? (int?)position.Rank : null));
            }
            result.Sort((a, b) => a.Release.ReleaseSequence.CompareTo(b.Release.ReleaseSequence));
            return new ReadOnlyCollection<TrafficSnapshot>(result);
        }

        // Read-only projections of the existing arbitration and commit order. The public list
        // remains release-ordered for compatibility and must never be used as a FIFO queue.
        private Dictionary<TrafficCar, QueuePosition> CaptureQueuePositions()
        {
            var result = new Dictionary<TrafficCar, QueuePosition>();
            var gates = new Dictionary<int, List<TrafficCar>>();
            var entries = new Dictionary<int, List<TrafficCar>>();
            var junctions = new Dictionary<int, List<BoundaryRequest>>();
            foreach (var car in _trafficCars)
            {
                if (car.GateId.HasValue)
                {
                    int id = car.GateId.Value;
                    if (!gates.TryGetValue(id, out var list)) gates.Add(id, list = new List<TrafficCar>());
                    list.Add(car);
                }
                else if (car.Destination.HasValue)
                {
                    int id = car.Destination.Value;
                    if (!entries.TryGetValue(id, out var list)) entries.Add(id, list = new List<TrafficCar>());
                    list.Add(car);
                }
                else if (car.State == TrafficState.WaitingAtJunction && car.OnLane)
                {
                    int segment = car.Route.SegmentIds[car.RouteIndex];
                    _trafficConfiguration.TryGetSegment(segment, out var lane);
                    var request = Request(car, (car.RouteIndex + 1) % car.Route.SegmentIds.Count,
                        false, lane.IncomingPriority);
                    if (!junctions.TryGetValue(request.NodeId, out var list))
                        junctions.Add(request.NodeId, list = new List<BoundaryRequest>());
                    list.Add(request);
                }
            }
            foreach (var pair in gates)
            {
                pair.Value.Sort((a, b) => a.GateOrder.CompareTo(b.GateOrder));
                for (int i = 0; i < pair.Value.Count; i++)
                    result.Add(pair.Value[i], new QueuePosition { Id = pair.Key, Rank = i });
            }
            foreach (var pair in entries)
            {
                // Entering cars commit on the next tick. Within a phase the holding loop
                // visits _trafficCars in insertion order, which this list preserves.
                int rank = 0;
                foreach (var state in new[] { TrafficState.EnteringGarage, TrafficState.WaitingForGarageEntry })
                    foreach (var car in pair.Value)
                        if (car.State == state)
                            result.Add(car, new QueuePosition { Id = pair.Key, Rank = rank++ });
            }
            foreach (var pair in junctions)
            {
                pair.Value.Sort(CompareRequests);
                for (int i = 0; i < pair.Value.Count; i++)
                    result.Add(pair.Value[i].Car, new QueuePosition { Id = pair.Key, Rank = i });
            }
            return result;
        }

        public int GetReservationCount(int garageId)
        {
            var count = 0;
            foreach (var car in _trafficCars)
                if (car.Destination == garageId) count++;
            return count;
        }

        /// <summary>
        /// Advances one logical tick. Lane movements and boundary requests use the previous tick's
        /// positions. Arbitration consumes capacity in a stable order before moves are committed.
        /// </summary>
        public DomainResult AdvanceTrafficTick()
        {
            if (_trafficConfiguration == null)
                return DomainResult.Failure(DomainErrorCode.InvalidTrafficConfiguration,
                    "Configure traffic and authored circulation itineraries before advancing.");

            // With no traffic or legal release, a tick is an identity transition on
            // gameplay state. Observing it twice proves this restricted deadlock.
            bool quiescentBeforeTick = IsQuiescentAndUnplayable();
            var config = _trafficConfiguration;
            var moves = new Dictionary<TrafficCar, int>();
            var requests = new List<BoundaryRequest>();
            var holding = new List<TrafficCar>();
            var gateHeads = new Dictionary<int, TrafficCar>();

            foreach (var car in _trafficCars)
            {
                if (car.Destination.HasValue) { holding.Add(car); continue; }
                if (car.GateId.HasValue)
                {
                    int gateId = car.GateId.Value;
                    if (!gateHeads.TryGetValue(gateId, out var head) || car.GateOrder < head.GateOrder)
                        gateHeads[gateId] = car;
                    continue;
                }
                var segmentId = car.Route.SegmentIds[car.RouteIndex];
                config.TryGetSegment(segmentId, out var lane);
                int end = lane.Length - config.EndClearance;
                if (car.Progress >= end)
                {
                    int next = (car.RouteIndex + 1) % car.Route.SegmentIds.Count;
                    requests.Add(Request(car, next, false, lane.IncomingPriority));
                    continue;
                }
                int limit = (int)Math.Min((long)end, (long)car.Progress + config.UnitsPerTick);
                foreach (var other in _trafficCars)
                    if (other != car && other.OnLane && other.Route.SegmentIds[other.RouteIndex] == segmentId &&
                        other.Progress > car.Progress)
                        limit = Math.Min(limit, other.Progress - config.Headway);
                moves.Add(car, Math.Max(car.Progress, limit));
            }

            foreach (var pair in gateHeads)
            {
                var car = pair.Value;
                config.TryGetSegment(car.Route.SegmentIds[car.RouteIndex], out var lane);
                requests.Add(Request(car, car.RouteIndex, false, lane.IncomingPriority));
            }

            // Only the first staged car from each source can leave this tick.
            var seenSources = new HashSet<int>();
            foreach (var release in _trafficStaging)
            {
                if (!seenSources.Add(release.SourceGarageId)) continue;
                var route = _itineraries[release.SourceGarageId];
                var car = new TrafficCar { Release = release, Route = route,
                    State = TrafficState.ReleaseStaged, ArrivalTick = _releaseTicks[release.ReleaseSequence] };
                config.TryGetSegment(route.SegmentIds[0], out var lane);
                requests.Add(Request(car, 0, true, lane.IncomingPriority));
            }
            requests.Sort(CompareRequests);

            var nextTick = TrafficTick + 1;
            foreach (var occupied in _junctionOccupancy.Values)
                occupied.RemoveAll(zone => !zone.Car.OnLane ||
                    zone.Car.Route.SegmentIds[zone.Car.RouteIndex] != zone.SegmentId ||
                    zone.Car.Progress >= zone.ClearProgress);
            var usedNodes = new HashSet<int>();
            var newLaneEntries = new HashSet<int>();
            var gateCounts = new Dictionary<int, int>();
            var reservations = new Dictionary<int, int>();
            var colors = new Dictionary<int, CarColor>();
            var decisions = new List<BoundaryDecision>(requests.Count);
            foreach (var car in _trafficCars)
            {
                if (car.GateId.HasValue) Increment(gateCounts, car.GateId.Value);
                if (car.Destination.HasValue)
                {
                    Increment(reservations, car.Destination.Value);
                    colors[car.Destination.Value] = car.Release.Car.Color;
                }
            }

            // Resolve resource claims against the previous tick's lane positions.
            foreach (var request in requests)
            {
                var car = request.Car;
                int? destination = car.OnLane && !request.Staged
                    ? FindAvailableEncounter(car, request.NextIndex, reservations, colors) : null;
                var decision = new BoundaryDecision { Request = request };
                decisions.Add(decision);
                if (destination.HasValue)
                {
                    Increment(reservations, destination.Value);
                    colors[destination.Value] = car.Release.Car.Color;
                    decision.Action = BoundaryAction.ReserveGarage;
                    decision.Destination = destination;
                    continue;
                }

                int targetId = car.Route.SegmentIds[request.NextIndex];
                _roadNetwork.TryGetSegment(targetId, out var target);
                if (target.IsBlocked) continue;
                if (_roadNetwork.TryGetGateForSegment(targetId, out var gate))
                {
                    bool open = IsTrafficGateOpen(gate.GateId).Value;
                    if (car.GateId.HasValue)
                    {
                        if (!open) continue;
                    }
                    else if (!open || Count(gateCounts, gate.GateId) > 0)
                    {
                        if (Count(gateCounts, gate.GateId) < config.GateHoldingCapacity)
                        {
                            Increment(gateCounts, gate.GateId);
                            decision.Action = BoundaryAction.JoinGate;
                            decision.GateId = gate.GateId;
                        }
                        continue;
                    }
                }
                if (!CanEnterLane(targetId) || newLaneEntries.Contains(targetId) ||
                    usedNodes.Contains(request.NodeId) || JunctionOccupied(request.NodeId, config.JunctionCapacity))
                    continue;
                decision.Action = BoundaryAction.EnterLane;
                newLaneEntries.Add(targetId);
                usedNodes.Add(request.NodeId);
                if (car.GateId.HasValue) gateCounts[car.GateId.Value]--;
            }

            foreach (var decision in decisions)
            {
                var request = decision.Request;
                var car = request.Car;
                if (decision.Action == BoundaryAction.Wait) { WaitAtBoundary(car); continue; }
                if (decision.Action == BoundaryAction.ReserveGarage)
                {
                    car.Destination = decision.Destination;
                    car.OnLane = false;
                    car.State = TrafficState.WaitingForGarageEntry;
                    car.Progress = 0;
                    continue;
                }
                LeavePreviousLocation(car, request.Staged);
                if (decision.Action == BoundaryAction.JoinGate)
                {
                    car.OnLane = false;
                    car.RouteIndex = request.NextIndex;
                    car.GateId = decision.GateId;
                    car.State = TrafficState.WaitingAtTrafficGate;
                    car.Progress = 0;
                    car.ArrivalTick = nextTick;
                    car.GateOrder = ++_nextGateOrder;
                    if (request.Staged) _trafficCars.Add(car);
                    continue;
                }
                if (car.HasEnteredRoad && request.NextIndex == 0) car.Lap++;
                car.GateId = null;
                car.RouteIndex = request.NextIndex;
                car.Progress = config.EndClearance;
                car.OnLane = true;
                car.HasEnteredRoad = true;
                car.State = TrafficState.OnRoad;
                if (request.Staged) _trafficCars.Add(car);
                if (!_junctionOccupancy.TryGetValue(request.NodeId, out var occupied))
                    _junctionOccupancy.Add(request.NodeId, occupied = new List<JunctionOccupancy>());
                occupied.Add(new JunctionOccupancy { Car = car, SegmentId = car.Route.SegmentIds[car.RouteIndex],
                    ClearProgress = config.EndClearance + config.JunctionZone });
            }

            foreach (var move in moves)
            {
                var car = move.Key;
                car.Progress = move.Value;
                config.TryGetSegment(car.Route.SegmentIds[car.RouteIndex], out var lane);
                car.State = TrafficState.OnRoad;
                if (car.Progress >= lane.Length - config.EndClearance) car.ArrivalTick = nextTick;
            }
            // Existing reservations commit after a full tick in the separate entry area.
            foreach (var car in holding)
            {
                if (car.State == TrafficState.WaitingForGarageEntry)
                {
                    car.State = TrafficState.EnteringGarage;
                    continue;
                }
                var admitted = _garagesById[car.Destination.Value].ReceiveReserved(car.Release.Car);
                if (!admitted.IsSuccess) return admitted;
                _trafficCars.Remove(car);
            }
            TrafficTick = nextTick;
            _isLost = quiescentBeforeTick && IsQuiescentAndUnplayable();
            return DomainResult.Success();
        }

        private BoundaryRequest Request(TrafficCar car, int index, bool staged, int priority)
        {
            _roadNetwork.TryGetSegment(car.Route.SegmentIds[index], out var segment);
            return new BoundaryRequest { Car = car, NextIndex = index, NodeId = segment.FromNodeId,
                Priority = priority, Staged = staged };
        }

        private int? FindAvailableEncounter(TrafficCar car, int nodeIndex,
            Dictionary<int, int> reservations, Dictionary<int, CarColor> colors)
        {
            foreach (var encounter in car.Route.Encounters)
            {
                if (encounter.NodeIndex != nodeIndex) continue;
                // The boundary at index zero is the first return to the source.
                // Admission is evaluated before the boundary advances the lap counter.
                bool returnedToStart = car.Lap > 0 || (nodeIndex == 0 && car.HasEnteredRoad);
                if (encounter.GarageId == car.Release.SourceGarageId && !returnedToStart)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    car.LastEncounterGarage = encounter.GarageId;
                    car.LastEncounterDecision = "Origin excluded until first loop completes";
#endif
                    continue;
                }
                int id = encounter.GarageId;
                var garage = _garagesById[id];
                int reserved = Count(reservations, id);
                var admission = garage.CanReceive(car.Release.Car);
                if (reserved >= _trafficConfiguration.GarageEntryCapacity ||
                    garage.Cars.Count + reserved >= garage.Capacity || !admission.IsSuccess)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    car.LastEncounterGarage = id;
                    car.LastEncounterDecision = reserved >= _trafficConfiguration.GarageEntryCapacity
                        ? "Entry holding full" : garage.Cars.Count + reserved >= garage.Capacity
                        ? "Capacity reserved or occupied" : admission.Error.Message;
#endif
                    continue;
                }
                if (colors.TryGetValue(id, out var color) && color != car.Release.Car.Color)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    car.LastEncounterGarage = id;
                    car.LastEncounterDecision = "Reserved color mismatch";
#endif
                    continue;
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                car.LastEncounterGarage = id;
                car.LastEncounterDecision = "Reserved";
#endif
                return id;
            }
            return null;
        }

        private bool CanEnterLane(int segmentId)
        {
            _trafficConfiguration.TryGetSegment(segmentId, out var lane);
            int count = 0;
            foreach (var car in _trafficCars)
            {
                if (!car.OnLane || car.Route.SegmentIds[car.RouteIndex] != segmentId) continue;
                count++;
                if (car.Progress - _trafficConfiguration.EndClearance < _trafficConfiguration.Headway) return false;
            }
            return count < lane.Capacity;
        }

        private static int Count(Dictionary<int, int> counts, int id) =>
            counts.TryGetValue(id, out var count) ? count : 0;

        private static void Increment(Dictionary<int, int> counts, int id) =>
            counts[id] = Count(counts, id) + 1;

        private bool JunctionOccupied(int node, int capacity) =>
            _junctionOccupancy.TryGetValue(node, out var occupied) && occupied.Count >= capacity;

        private void LeavePreviousLocation(TrafficCar car, bool staged)
        {
            if (!staged) return;
            _trafficStaging.Remove(car.Release);
            _releaseTicks.Remove(car.Release.ReleaseSequence);
        }

        private static void WaitAtBoundary(TrafficCar car)
        {
            if (car.State != TrafficState.ReleaseStaged && !car.GateId.HasValue)
                car.State = TrafficState.WaitingAtJunction;
        }

        private static int CompareCars(TrafficCar a, TrafficCar b)
        {
            int result = a.ArrivalTick.CompareTo(b.ArrivalTick);
            if (result != 0) return result;
            result = a.Release.ReleaseSequence.CompareTo(b.Release.ReleaseSequence);
            if (result != 0) return result;
            result = a.Release.BatchOrder.CompareTo(b.Release.BatchOrder);
            return result != 0 ? result : a.Release.Car.Id.CompareTo(b.Release.Car.Id);
        }

        private static int CompareRequests(BoundaryRequest a, BoundaryRequest b)
        {
            int result = a.Car.ArrivalTick.CompareTo(b.Car.ArrivalTick);
            if (result != 0) return result;
            result = a.Priority.CompareTo(b.Priority);
            return result != 0 ? result : CompareCars(a.Car, b.Car);
        }
    }
}
