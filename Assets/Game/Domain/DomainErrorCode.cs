namespace GarageSort.Domain
{
    /// <summary>Stable error identifiers returned by domain validation and operations.</summary>
    public enum DomainErrorCode
    {
        None,
        InvalidConfiguration,
        InvalidCapacity,
        InitialOccupancyExceedsCapacity,
        InvalidInitialState,
        UnsupportedGarageState,
        InvalidCar,
        InvalidCarColor,
        DuplicateGarageId,
        DuplicateCarId,
        GarageNotFound,
        GarageEmpty,
        GarageFull,
        GarageCompleted,
        ColorMismatch,
        InvalidRoadConfiguration,
        InvalidRoute,
        NoConfiguredRoute,
        RoadBlocked,
        TransferInProgress,
        TransferRequired,
        NoActiveTransfer,
        StaleOperationId,
        InvalidTransfer
    }
}
