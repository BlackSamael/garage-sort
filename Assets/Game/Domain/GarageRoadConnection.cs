using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Direct garage-to-road-node bindings; no intermediate road nodes are created.</summary>
    public sealed class GarageRoadConnection
    {
        private readonly ReadOnlyCollection<int> _entryNodeIds;
        private readonly ReadOnlyCollection<int> _exitNodeIds;

        public GarageRoadConnection(int garageId, int entryNodeId, int exitNodeId)
            : this(garageId, new[] { entryNodeId }, new[] { exitNodeId })
        {
        }

        public GarageRoadConnection(int garageId, IEnumerable<int> entryNodeIds, IEnumerable<int> exitNodeIds)
        {
            if (entryNodeIds == null) throw new ArgumentNullException(nameof(entryNodeIds));
            if (exitNodeIds == null) throw new ArgumentNullException(nameof(exitNodeIds));
            GarageId = garageId;
            _entryNodeIds = new List<int>(entryNodeIds).AsReadOnly();
            _exitNodeIds = new List<int>(exitNodeIds).AsReadOnly();
        }

        public int GarageId { get; }
        public IReadOnlyList<int> EntryNodeIds => _entryNodeIds;
        public IReadOnlyList<int> ExitNodeIds => _exitNodeIds;

        internal bool HasEntryNode(int nodeId)
        {
            for (var i = 0; i < _entryNodeIds.Count; i++)
                if (_entryNodeIds[i] == nodeId) return true;
            return false;
        }

        internal bool HasExitNode(int nodeId)
        {
            for (var i = 0; i < _exitNodeIds.Count; i++)
                if (_exitNodeIds[i] == nodeId) return true;
            return false;
        }
    }
}
