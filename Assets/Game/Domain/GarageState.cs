namespace GarageSort.Domain
{
    /// <summary>Runtime state of a garage.</summary>
    public enum GarageState
    {
        Empty,
        MixedSource,
        Filling,
        Completed,
        Locked
    }
}
