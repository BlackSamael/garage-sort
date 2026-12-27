using NUnit.Framework;

namespace GarageSort.Domain.Tests
{
    public sealed class GarageDomainTests
    {
        [Test]
        public void EmptyGarageAcceptsAnyValidColorAndAssignsIt()
        {
            var garage = CreateGarage(10, 3, GarageState.Empty, null);

            var result = garage.TryReceive(new Car(1, CarColor.Blue));

            Assert.That(result.IsSuccess, Is.True);
            var snapshot = garage.CaptureSnapshot();
            Assert.That(snapshot.State, Is.EqualTo(GarageState.Filling));
            Assert.That(snapshot.AssignedColor, Is.EqualTo(CarColor.Blue));
            Assert.That(snapshot.Cars.Count, Is.EqualTo(1));
            Assert.That(snapshot.Cars[0].Id, Is.EqualTo(1));
        }

        [Test]
        public void FillingGarageAcceptsMatchingColorAtFarEnd()
        {
            var garage = CreateGarage(10, 4, GarageState.Filling, CarColor.Red, new Car(1, CarColor.Red));

            var result = garage.TryReceive(new Car(2, CarColor.Red));

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(garage.Cars.Count, Is.EqualTo(2));
            Assert.That(garage.Cars[0].Id, Is.EqualTo(1));
            Assert.That(garage.Cars[1].Id, Is.EqualTo(2));
        }

        [Test]
        public void FillingGarageRejectsDifferentColorWithoutMutation()
        {
            var garage = CreateGarage(10, 4, GarageState.Filling, CarColor.Red, new Car(1, CarColor.Red));
            var before = garage.CaptureSnapshot();

            var result = garage.TryReceive(new Car(2, CarColor.Blue));

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.ColorMismatch));
            AssertSnapshotEqual(before, garage.CaptureSnapshot());
        }

        [Test]
        public void FillingReceiveAppendsFarEndAndKeepsExitNearestOrder()
        {
            var garage = CreateGarage(
                10,
                4,
                GarageState.Filling,
                CarColor.Red,
                new Car(1, CarColor.Red),
                new Car(2, CarColor.Red));

            Assert.That(garage.TryReceive(new Car(3, CarColor.Red)).IsSuccess, Is.True);
            Assert.That(garage.Cars[0].Id, Is.EqualTo(1));
            Assert.That(garage.Cars[1].Id, Is.EqualTo(2));
            Assert.That(garage.Cars[2].Id, Is.EqualTo(3));

            Assert.That(garage.NextCarToExit.Id, Is.EqualTo(1));
        }

        [Test]
        public void ReleasingLastFillingCarReturnsGarageToEmptyAndClearsColor()
        {
            var board = CreateBoard(new GarageConfiguration(10, 3, GarageState.Filling,
                CarColor.Green, new[] { new Car(1, CarColor.Green) }, 3));
            var released = board.ReleaseBatch(10);
            Assert.That(released.IsSuccess, Is.True);
            Assert.That(board.GetGarage(10).Value.State, Is.EqualTo(GarageState.Empty));
            Assert.That(board.GetGarage(10).Value.AssignedColor, Is.Null);
            Assert.That(board.GetGarage(10).Value.Cars.Count, Is.Zero);
        }

        [Test]
        public void MixedSourceAcceptsNextToExitColorAndAppendsFarEnd()
        {
            var garage = CreateGarage(
                10,
                5,
                GarageState.MixedSource,
                null,
                new Car(1, CarColor.Red),
                new Car(2, CarColor.Blue),
                new Car(3, CarColor.Green));

            var result = garage.TryReceive(new Car(4, CarColor.Red));

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(garage.Cars.Count, Is.EqualTo(4));
            Assert.That(garage.Cars[0].Id, Is.EqualTo(1));
            Assert.That(garage.Cars[1].Id, Is.EqualTo(2));
            Assert.That(garage.Cars[2].Id, Is.EqualTo(3));
            Assert.That(garage.Cars[3].Id, Is.EqualTo(4));
            Assert.That(garage.NextCarToExit.Id, Is.EqualTo(1));

            Assert.That(garage.NextCarToExit.Id, Is.EqualTo(1));
        }

        [Test]
        public void MixedSourceRejectsColorPresentDeeperWhenItDiffersFromExitCar()
        {
            var garage = CreateGarage(
                10,
                5,
                GarageState.MixedSource,
                null,
                new Car(1, CarColor.Red),
                new Car(2, CarColor.Blue),
                new Car(3, CarColor.Green));
            var before = garage.CaptureSnapshot();

            var result = garage.TryReceive(new Car(4, CarColor.Blue));

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.ColorMismatch));
            AssertSnapshotEqual(before, garage.CaptureSnapshot());
        }

        [Test]
        public void MixedSourceNextToExitValidationUsesNewHeadAfterRelease()
        {
            var garage = CreateGarage(
                10,
                4,
                GarageState.MixedSource,
                null,
                new Car(1, CarColor.Red),
                new Car(2, CarColor.Blue));

            var board = CreateBoard(new GarageConfiguration(10, 4, GarageState.MixedSource, null,
                new[] { new Car(1, CarColor.Red), new Car(2, CarColor.Blue) }, 4));
            var result = board.ReleaseBatch(10);
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.Cars[0].Car.Id, Is.EqualTo(1));
            Assert.That(board.GetGarage(10).Value.Cars[0].Id, Is.EqualTo(2));
        }

        [Test]
        public void ReleasingLastMixedSourceCarReturnsGarageToEmpty()
        {
            var board = CreateBoard(new GarageConfiguration(10, 3, GarageState.MixedSource, null,
                new[] { new Car(1, CarColor.Purple) }, 3));
            Assert.That(board.ReleaseBatch(10).IsSuccess, Is.True);
            Assert.That(board.GetGarage(10).Value.State, Is.EqualTo(GarageState.Empty));
            Assert.That(board.GetGarage(10).Value.AssignedColor, Is.Null);
        }

        [Test]
        public void FullUniformFillingGarageCompletesAndKeepsAssignedColor()
        {
            var garage = CreateGarage(10, 2, GarageState.Filling, CarColor.Yellow, new Car(1, CarColor.Yellow));

            var result = garage.TryReceive(new Car(2, CarColor.Yellow));

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(garage.State, Is.EqualTo(GarageState.Completed));
            Assert.That(garage.AssignedColor, Is.EqualTo(CarColor.Yellow));
        }

        [Test]
        public void FullUniformMixedSourceCompletesAndAssignsUniformColor()
        {
            var garage = CreateGarage(
                10,
                3,
                GarageState.MixedSource,
                null,
                new Car(1, CarColor.Red),
                new Car(2, CarColor.Red));

            var result = garage.TryReceive(new Car(3, CarColor.Red));

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(garage.State, Is.EqualTo(GarageState.Completed));
            Assert.That(garage.AssignedColor, Is.EqualTo(CarColor.Red));
            Assert.That(garage.Cars.Count, Is.EqualTo(3));
        }

        [Test]
        public void EmptyGarageWithCapacityOneCompletesWhenFirstCarArrives()
        {
            var garage = CreateGarage(10, 1, GarageState.Empty, null);

            var result = garage.TryReceive(new Car(1, CarColor.Green));

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(garage.State, Is.EqualTo(GarageState.Completed));
            Assert.That(garage.AssignedColor, Is.EqualTo(CarColor.Green));
        }

        [Test]
        public void CompletedGarageRejectsReceiveAndReleaseWithoutMutation()
        {
            var garage = CreateGarage(10, 2, GarageState.Completed, CarColor.Blue,
                new Car(1, CarColor.Blue), new Car(2, CarColor.Blue));
            var before = garage.CaptureSnapshot();

            var receive = garage.TryReceive(new Car(3, CarColor.Blue));

            Assert.That(receive.IsSuccess, Is.False);
            Assert.That(receive.Error.Code, Is.EqualTo(DomainErrorCode.GarageCompleted));
            AssertSnapshotEqual(before, garage.CaptureSnapshot());
        }

        [Test]
        public void EmptyGarageBatchReleaseFails()
        {
            var board = CreateBoard(new GarageConfiguration(10, 2, GarageState.Empty, null, new Car[0], 2));
            var result = board.ReleaseBatch(10);

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.GarageEmpty));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void GarageRejectsNonpositiveCapacity(int capacity)
        {
            var config = new GarageConfiguration(10, capacity, GarageState.Empty, null, new Car[0]);

            var result = Garage.Create(config);

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.InvalidCapacity));
            Assert.That(result.Error.Message, Is.Not.Empty);
        }

        [Test]
        public void GarageRejectsInitialOccupancyAboveCapacity()
        {
            var config = new GarageConfiguration(10, 1, GarageState.MixedSource, null,
                new[] { new Car(1, CarColor.Red), new Car(2, CarColor.Blue) });

            var result = Garage.Create(config);

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.InitialOccupancyExceedsCapacity));
        }

        [Test]
        public void GarageRejectsDuplicateCarIdInItsInitialQueue()
        {
            var config = new GarageConfiguration(10, 3, GarageState.MixedSource, null,
                new[] { new Car(1, CarColor.Red), new Car(1, CarColor.Blue) });

            var result = Garage.Create(config);

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.DuplicateCarId));
        }

        [Test]
        public void GarageRejectsInvalidIncomingColorWithoutMutation()
        {
            var garage = CreateGarage(10, 3, GarageState.Empty, null);
            var result = garage.TryReceive(new Car(1, (CarColor)999));

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.InvalidCarColor));
            Assert.That(garage.State, Is.EqualTo(GarageState.Empty));
            Assert.That(garage.Cars.Count, Is.Zero);
        }

        private static Garage CreateGarage(int id, int capacity, GarageState state, CarColor? assignedColor, params Car[] cars)
        {
            var result = Garage.Create(new GarageConfiguration(id, capacity, state, assignedColor, cars));
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            return result.Value;
        }

        private static BoardState CreateBoard(params GarageConfiguration[] configurations)
        {
            var result = BoardState.Create(configurations);
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            return result.Value;
        }

        private static void AssertSnapshotEqual(GarageSnapshot expected, GarageSnapshot actual)
        {
            Assert.That(actual.GarageId, Is.EqualTo(expected.GarageId));
            Assert.That(actual.Capacity, Is.EqualTo(expected.Capacity));
            Assert.That(actual.State, Is.EqualTo(expected.State));
            Assert.That(actual.AssignedColor, Is.EqualTo(expected.AssignedColor));
            Assert.That(actual.Cars.Count, Is.EqualTo(expected.Cars.Count));
            for (var i = 0; i < expected.Cars.Count; i++)
            {
                Assert.That(actual.Cars[i].Id, Is.EqualTo(expected.Cars[i].Id));
                Assert.That(actual.Cars[i].Color, Is.EqualTo(expected.Cars[i].Color));
            }
        }
    }
}
