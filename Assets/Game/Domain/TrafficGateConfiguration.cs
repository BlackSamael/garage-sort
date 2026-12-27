namespace GarageSort.Domain
{
    /// <summary>A gate blocks one road segment until its configured garage is Completed.</summary>
    public sealed class TrafficGateConfiguration
    {
        public TrafficGateConfiguration(int gateId, int segmentId, int unlockGarageId)
        {
            GateId = gateId;
            SegmentId = segmentId;
            UnlockGarageId = unlockGarageId;
        }

        public int GateId { get; }
        public int SegmentId { get; }
        public int UnlockGarageId { get; }
    }
}
