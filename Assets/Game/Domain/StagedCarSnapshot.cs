namespace GarageSort.Domain
{
    /// <summary>Immutable ownership record for a car waiting in a garage's release staging area.</summary>
    public sealed class StagedCarSnapshot
    {
        internal StagedCarSnapshot(Car car, int sourceGarageId, long batchId, int batchOrder,
            long releaseSequence)
        {
            Car = new Car(car.Id, car.Color);
            SourceGarageId = sourceGarageId;
            BatchId = batchId;
            BatchOrder = batchOrder;
            ReleaseSequence = releaseSequence;
        }

        public Car Car { get; }
        public int SourceGarageId { get; }
        public long BatchId { get; }
        public int BatchOrder { get; }
        public long ReleaseSequence { get; }
    }
}
