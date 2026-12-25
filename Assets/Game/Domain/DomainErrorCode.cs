namespace GarageSort.Domain
{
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
        InsufficientStagingCapacity,
        ColorMismatch,
        InvalidRoadConfiguration,
        InvalidRoute,
        NoConfiguredRoute,
        RoadBlocked,
        InvalidTrafficConfiguration
    }
}
