using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>An immutable authored route for one directed garage pair.</summary>
    public sealed class FixedRoute
    {
        private readonly ReadOnlyCollection<int> _orderedNodeIds;
        private readonly ReadOnlyCollection<int> _orderedSegmentIds;

        public FixedRoute(int sourceGarageId, int destinationGarageId,
            IEnumerable<int> orderedNodeIds, IEnumerable<int> orderedSegmentIds)
        {
            if (orderedNodeIds == null) throw new ArgumentNullException(nameof(orderedNodeIds));
            if (orderedSegmentIds == null) throw new ArgumentNullException(nameof(orderedSegmentIds));
            SourceGarageId = sourceGarageId;
            DestinationGarageId = destinationGarageId;
            _orderedNodeIds = Array.AsReadOnly(new List<int>(orderedNodeIds).ToArray());
            _orderedSegmentIds = Array.AsReadOnly(new List<int>(orderedSegmentIds).ToArray());
        }

        public int SourceGarageId { get; }
        public int DestinationGarageId { get; }
        public IReadOnlyList<int> OrderedNodeIds => _orderedNodeIds;
        public IReadOnlyList<int> OrderedSegmentIds => _orderedSegmentIds;
    }
}
