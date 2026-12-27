using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>A garage accessible at a particular node of a circulation loop.</summary>
    public sealed class GarageEncounter
    {
        public GarageEncounter(int nodeIndex, int garageId)
        {
            NodeIndex = nodeIndex;
            GarageId = garageId;
        }
        public int NodeIndex { get; }
        public int GarageId { get; }
    }

    /// <summary>
    /// A closed directed loop starting at the source exit. Segment order defines every junction turn.
    /// Node index zero is the start node and the final segment returns to it.
    /// </summary>
    public sealed class CirculationItinerary
    {
        private readonly ReadOnlyCollection<int> _segments;
        private readonly ReadOnlyCollection<GarageEncounter> _encounters;
        private readonly bool _hasEncounterList;

        public CirculationItinerary(int sourceGarageId, IEnumerable<int> segmentIds,
            IEnumerable<GarageEncounter> encounters)
        {
            SourceGarageId = sourceGarageId;
            _hasEncounterList = encounters != null;
            _segments = new List<int>(segmentIds ?? new int[0]).AsReadOnly();
            _encounters = new List<GarageEncounter>(encounters ?? new GarageEncounter[0]).AsReadOnly();
        }
        public int SourceGarageId { get; }
        public IReadOnlyList<int> SegmentIds => _segments;
        public IReadOnlyList<GarageEncounter> Encounters => _encounters;

        internal DomainResult Validate(RoadNetwork roads, HashSet<int> garageIds)
        {
            if (!garageIds.Contains(SourceGarageId) || !roads.TryGetConnection(SourceGarageId, out var source) ||
                _segments.Count == 0 || !_hasEncounterList)
                return Invalid("Source garage or loop segments are missing.");
            RoadSegment first = null;
            RoadSegment previous = null;
            for (var i = 0; i < _segments.Count; i++)
            {
                if (!roads.TryGetSegment(_segments[i], out var segment))
                    return Invalid($"Segment {_segments[i]} does not exist.");
                if (previous != null && previous.ToNodeId != segment.FromNodeId)
                    return Invalid($"Segments {previous.Id} and {segment.Id} are disconnected.");
                if (first == null) first = segment;
                previous = segment;
            }
            if (previous.ToNodeId != first.FromNodeId || !source.HasExitNode(first.FromNodeId))
                return Invalid("Loop must close at the source exit node.");
            var lastIndex = -1;
            foreach (var encounter in _encounters)
            {
                if (encounter == null || encounter.NodeIndex < lastIndex || encounter.NodeIndex < 0 ||
                    encounter.NodeIndex >= _segments.Count || !garageIds.Contains(encounter.GarageId) ||
                    !roads.TryGetConnection(encounter.GarageId, out var binding))
                    return Invalid("Encounters must have valid garages and nondecreasing node indices.");
                roads.TryGetSegment(_segments[encounter.NodeIndex], out var outgoing);
                if (!binding.HasEntryNode(outgoing.FromNodeId))
                    return Invalid($"Garage {encounter.GarageId} is not bound to encounter node {outgoing.FromNodeId}.");
                lastIndex = encounter.NodeIndex;
            }
            return DomainResult.Success();
        }

        private DomainResult Invalid(string message) => DomainResult.Failure(
            DomainErrorCode.InvalidTrafficConfiguration, $"Itinerary for garage {SourceGarageId}: {message}");
    }
}
