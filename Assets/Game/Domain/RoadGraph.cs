using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Immutable logical directed graph. It contains no scene or presentation data.</summary>
    public sealed class RoadGraph
    {
        private readonly Dictionary<int, RoadNode> _nodesById;
        private readonly Dictionary<int, RoadSegment> _segmentsById;
        private readonly ReadOnlyCollection<RoadNode> _nodes;
        private readonly ReadOnlyCollection<RoadSegment> _segments;

        private RoadGraph(Dictionary<int, RoadNode> nodesById, Dictionary<int, RoadSegment> segmentsById,
            List<RoadNode> nodes, List<RoadSegment> segments)
        {
            _nodesById = nodesById;
            _segmentsById = segmentsById;
            _nodes = nodes.AsReadOnly();
            _segments = segments.AsReadOnly();
        }

        public IReadOnlyList<RoadNode> Nodes => _nodes;
        public IReadOnlyList<RoadSegment> Segments => _segments;

        public static DomainResult<RoadGraph> Create(IEnumerable<RoadNode> nodes, IEnumerable<RoadSegment> segments)
        {
            if (nodes == null || segments == null)
            {
                return DomainResult<RoadGraph>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                    "Road nodes and segments cannot be null.");
            }

            var nodesById = new Dictionary<int, RoadNode>();
            var nodeList = new List<RoadNode>();
            foreach (var node in nodes)
            {
                if (node == null)
                {
                    return DomainResult<RoadGraph>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                        "Road graph cannot contain a null node.");
                }

                if (nodesById.ContainsKey(node.Id))
                {
                    return DomainResult<RoadGraph>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                        $"Road node ID {node.Id} is duplicated.");
                }

                nodesById.Add(node.Id, node);
                nodeList.Add(node);
            }

            var segmentsById = new Dictionary<int, RoadSegment>();
            var segmentList = new List<RoadSegment>();
            foreach (var segment in segments)
            {
                if (segment == null)
                {
                    return DomainResult<RoadGraph>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                        "Road graph cannot contain a null segment.");
                }

                if (segmentsById.ContainsKey(segment.Id))
                {
                    return DomainResult<RoadGraph>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                        $"Road segment ID {segment.Id} is duplicated.");
                }

                if (!nodesById.ContainsKey(segment.FromNodeId) || !nodesById.ContainsKey(segment.ToNodeId))
                {
                    return DomainResult<RoadGraph>.Failure(DomainErrorCode.InvalidRoadConfiguration,
                        $"Road segment {segment.Id} references a missing endpoint node.");
                }

                segmentsById.Add(segment.Id, segment);
                segmentList.Add(segment);
            }

            return DomainResult<RoadGraph>.Success(
                new RoadGraph(nodesById, segmentsById, nodeList, segmentList));
        }

        internal bool HasNode(int nodeId) => _nodesById.ContainsKey(nodeId);
        internal bool TryGetSegment(int segmentId, out RoadSegment segment) => _segmentsById.TryGetValue(segmentId, out segment);
    }
}
