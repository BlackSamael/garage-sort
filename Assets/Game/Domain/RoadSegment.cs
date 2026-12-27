namespace GarageSort.Domain
{
    /// <summary>A directed connection between two road nodes.</summary>
    public sealed class RoadSegment
    {
        public RoadSegment(int id, int fromNodeId, int toNodeId, bool isBlocked = false)
        {
            Id = id;
            FromNodeId = fromNodeId;
            ToNodeId = toNodeId;
            IsBlocked = isBlocked;
        }

        public int Id { get; }
        public int FromNodeId { get; }
        public int ToNodeId { get; }

        /// <summary>Authored permanent blockage. Traffic Gate blockage is tracked separately.</summary>
        public bool IsBlocked { get; }
    }
}
