using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Logical settings for one directed lane and its junction priority. Lower priority values go first.</summary>
    public sealed class TrafficSegmentSettings
    {
        public TrafficSegmentSettings(int segmentId, int length, int capacity, int incomingPriority)
        {
            SegmentId = segmentId;
            Length = length;
            Capacity = capacity;
            IncomingPriority = incomingPriority;
        }

        public int SegmentId { get; }
        public int Length { get; }
        public int Capacity { get; }
        public int IncomingPriority { get; }
    }

    /// <summary>Immutable logical traffic settings. All distances are integer simulation units.</summary>
    public sealed class TrafficConfiguration
    {
        private readonly ReadOnlyCollection<TrafficSegmentSettings> _segments;
        private readonly Dictionary<int, TrafficSegmentSettings> _byId;

        public TrafficConfiguration(IEnumerable<TrafficSegmentSettings> segments, int headway,
            int endClearance, int unitsPerTick, int junctionZone, int junctionCapacity,
            int garageEntryCapacity, int gateHoldingCapacity)
        {
            var copy = segments == null ? new List<TrafficSegmentSettings>() : new List<TrafficSegmentSettings>(segments);
            _segments = copy.AsReadOnly();
            _byId = new Dictionary<int, TrafficSegmentSettings>();
            foreach (var segment in copy)
                if (segment != null && !_byId.ContainsKey(segment.SegmentId))
                    _byId.Add(segment.SegmentId, segment);
            Headway = headway;
            EndClearance = endClearance;
            UnitsPerTick = unitsPerTick;
            JunctionZone = junctionZone;
            JunctionCapacity = junctionCapacity;
            GarageEntryCapacity = garageEntryCapacity;
            GateHoldingCapacity = gateHoldingCapacity;
        }

        public IReadOnlyList<TrafficSegmentSettings> Segments => _segments;
        public int Headway { get; }
        public int EndClearance { get; }
        public int UnitsPerTick { get; }
        public int JunctionZone { get; }
        public int JunctionCapacity { get; }
        public int GarageEntryCapacity { get; }
        public int GateHoldingCapacity { get; }
        internal bool TryGetSegment(int id, out TrafficSegmentSettings segment) => _byId.TryGetValue(id, out segment);

        internal DomainResult Validate(RoadNetwork roads)
        {
            if (roads == null || Headway <= 0 || EndClearance <= 0 || UnitsPerTick <= 0 ||
                UnitsPerTick > Headway || JunctionZone <= 0 || JunctionCapacity <= 0 ||
                GarageEntryCapacity <= 0 || GateHoldingCapacity <= 0)
                return DomainResult.Failure(DomainErrorCode.InvalidTrafficConfiguration,
                    "Traffic requires a road network, positive capacities and distances, and a speed no greater than headway.");
            if (_byId.Count != _segments.Count || _segments.Count != roads.Graph.Segments.Count)
                return DomainResult.Failure(DomainErrorCode.InvalidTrafficConfiguration,
                    "Provide exactly one traffic setting for each road segment.");
            foreach (var road in roads.Graph.Segments)
            {
                if (!TryGetSegment(road.Id, out var segment) || segment.Length < 2L * EndClearance ||
                    segment.Capacity <= 0 || segment.Capacity > 1L + (segment.Length - 2L * EndClearance) / Headway ||
                    JunctionZone > segment.Length - 2L * EndClearance)
                    return DomainResult.Failure(DomainErrorCode.InvalidTrafficConfiguration,
                        $"Segment {road.Id} has missing or incompatible length, capacity, clearance, or junction settings.");
            }
            return DomainResult.Success();
        }
    }
}
