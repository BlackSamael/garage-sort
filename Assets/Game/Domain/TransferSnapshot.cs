namespace GarageSort.Domain
{
    /// <summary>Immutable information Application and Presentation need for the active transfer.</summary>
    public sealed class TransferSnapshot
    {
        internal TransferSnapshot(TransferOperationId operationId, Car car, int sourceGarageId,
            int sourceQueueIndex, GarageState sourceState, CarColor? sourceAssignedColor,
            int destinationGarageId, FixedRoute route)
        {
            OperationId = operationId;
            Car = new Car(car.Id, car.Color);
            SourceGarageId = sourceGarageId;
            SourceQueueIndex = sourceQueueIndex;
            SourceState = sourceState;
            SourceAssignedColor = sourceAssignedColor;
            DestinationGarageId = destinationGarageId;
            Route = route;
        }

        public TransferOperationId OperationId { get; }
        public Car Car { get; }
        public int SourceGarageId { get; }
        public int SourceQueueIndex { get; }
        public GarageState SourceState { get; }
        public CarColor? SourceAssignedColor { get; }
        public int DestinationGarageId { get; }
        public int DestinationReservedCapacity => 1;
        public FixedRoute Route { get; }
    }
}
