namespace GarageSort.Domain
{
    public enum TrafficState
    {
        ReleaseStaged,
        OnRoad,
        WaitingAtJunction,
        WaitingAtTrafficGate,
        WaitingForGarageEntry,
        EnteringGarage
    }

    /// <summary>Immutable view of one traffic-owned car. Segment progress is measured in logical units.</summary>
    public sealed class TrafficSnapshot
    {
        internal TrafficSnapshot(StagedCarSnapshot release, CirculationItinerary itinerary,
            TrafficState state, int? segmentId, int progress, int routeIndex, long lap,
            int? gateId, int? destinationGarageId, int? waitingQueueId, int? waitingQueueRank)
        {
            Release = release;
            Itinerary = itinerary;
            State = state;
            SegmentId = segmentId;
            Progress = progress;
            RouteIndex = routeIndex;
            Lap = lap;
            GateId = gateId;
            DestinationGarageId = destinationGarageId;
            WaitingQueueId = waitingQueueId;
            WaitingQueueRank = waitingQueueRank;
        }
        public StagedCarSnapshot Release { get; }
        public CirculationItinerary Itinerary { get; }
        public TrafficState State { get; }
        public int? SegmentId { get; }
        public int Progress { get; }
        public int RouteIndex { get; }
        public long Lap { get; }
        public int? GateId { get; }
        public int? DestinationGarageId { get; }
        /// <summary>Gate, garage, or junction node ID, interpreted using State. Null outside a queue.</summary>
        public int? WaitingQueueId { get; }
        /// <summary>Zero-based position in that queue, with zero next. Entry ranks reflect commit order.</summary>
        public int? WaitingQueueRank { get; }
    }
}
