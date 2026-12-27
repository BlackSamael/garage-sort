namespace GarageSort.Domain
{
    /// <summary>A stable logical point in the directed road graph.</summary>
    public sealed class RoadNode
    {
        public RoadNode(int id)
        {
            Id = id;
        }

        public int Id { get; }
    }
}
