using System.Collections.Generic;
using GarageSort.Data;
using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Presentation
{
    // A rendered pose is derived from snapshots. It is never fed back into the simulation.
    internal struct TrafficPose
    {
        public Vector2 Position, Direction;
        public float Scale;
        public int? SegmentId;
        public GarageView Parent;
    }

    internal sealed class TrafficVisualMapper
    {
        private readonly Dictionary<int, GarageView> _garages;
        private readonly Dictionary<int, RoadSegmentView> _roads;
        private readonly Dictionary<int, int> _lengths = new Dictionary<int, int>();
        private readonly int _headway;

        public TrafficVisualMapper(LevelDefinition level, Dictionary<int, GarageView> garages,
            Dictionary<int, RoadSegmentView> roads)
        {
            _garages = garages;
            _roads = roads;
            _headway = level.Traffic.Headway;
            foreach (var segment in level.Traffic.Segments) _lengths.Add(segment.SegmentId, segment.Length);
        }

        public Dictionary<int, TrafficPose> Capture(IReadOnlyList<GarageSnapshot> garages,
            IReadOnlyList<TrafficSnapshot> traffic)
        {
            var poses = new Dictionary<int, TrafficPose>();
            var counts = new Dictionary<int, int>();
            foreach (var garage in garages)
            {
                var view = _garages[garage.GarageId];
                counts[garage.GarageId] = garage.Cars.Count;
                for (int i = 0; i < garage.Cars.Count; i++)
                    poses.Add(garage.Cars[i].Id, new TrafficPose {
                        Position = view.SlotPosition(i), Direction = view.transform.up,
                        Scale = view.CarScale, Parent = view });
            }

            foreach (var car in traffic)
            {
                var source = _garages[car.Release.SourceGarageId];
                var pose = new TrafficPose { Scale = source.CarScale, Direction = source.transform.up };
                if (car.SegmentId.HasValue)
                {
                    var road = _roads[car.SegmentId.Value];
                    pose.Position = Vector2.Lerp(road.VisualStart, road.VisualEnd,
                        (float)car.Progress / _lengths[car.SegmentId.Value]);
                    pose.Direction = (road.VisualEnd - road.VisualStart).normalized;
                    pose.SegmentId = car.SegmentId;
                }
                else if (car.GateId.HasValue)
                {
                    int rank = car.WaitingQueueRank.Value;
                    // The Domain queues at the next segment's entrance. Back up along the itinerary.
                    pose = BeforeNode(car, (rank + 1) * _headway, pose);
                }
                else if (car.DestinationGarageId.HasValue)
                {
                    var target = _garages[car.DestinationGarageId.Value];
                    int rank = car.WaitingQueueRank.Value;
                    int slot = Mathf.Min(counts[car.DestinationGarageId.Value] + rank, target.SlotCount - 1);
                    Vector2 direction = target.transform.up;
                    Vector2 waiting = target.ExitPoint + direction * (0.65f + rank * 0.8f);
                    pose.Position = car.State == TrafficState.EnteringGarage
                        ? Vector2.Lerp(waiting, target.SlotPosition(slot), 0.65f) : waiting;
                    pose.Direction = -direction;
                    pose.Scale = target.CarScale;
                }
                else
                {
                    // Staging has no lane position yet. Spread the batch along the exit approach.
                    pose.Position = source.ExitPoint + (Vector2)source.transform.up *
                        (0.65f + car.Release.BatchOrder * 0.8f);
                }
                poses.Add(car.Release.Car.Id, pose);
            }
            return poses;
        }

        private TrafficPose BeforeNode(TrafficSnapshot car, float distance, TrafficPose pose)
        {
            var ids = car.Itinerary.SegmentIds;
            int index = car.RouteIndex;
            // Bounded traversal also supports a holding queue spanning a short segment.
            for (int i = 0; i < ids.Count; i++)
            {
                index = (index + ids.Count - 1) % ids.Count;
                int id = ids[index];
                var road = _roads[id];
                if (distance <= _lengths[id] || i == ids.Count - 1)
                {
                    pose.Position = Vector2.Lerp(road.VisualEnd, road.VisualStart,
                        Mathf.Clamp01(distance / _lengths[id]));
                    pose.Direction = (road.VisualEnd - road.VisualStart).normalized;
                    pose.SegmentId = id;
                    return pose;
                }
                distance -= _lengths[id];
            }
            return pose;
        }

        public Vector2 Interpolate(TrafficPose from, TrafficPose to, float alpha)
        {
            if (from.SegmentId.HasValue && to.SegmentId.HasValue && from.SegmentId != to.SegmentId)
            {
                // Follow the junction rather than cutting diagonally across the turn.
                Vector2 junction = _roads[from.SegmentId.Value].VisualEnd;
                var a = Vector2.Distance(from.Position, junction);
                var b = Vector2.Distance(junction, to.Position);
                if (a + b > 0.0001f)
                {
                    float distance = alpha * (a + b);
                    return distance <= a && a > 0.0001f
                        ? Vector2.Lerp(from.Position, junction, distance / a)
                        : Vector2.Lerp(junction, to.Position, b > 0.0001f ? (distance - a) / b : 1f);
                }
            }
            return Vector2.Lerp(from.Position, to.Position, alpha);
        }
    }
}
