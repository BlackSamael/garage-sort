using System.Collections.Generic;
using NUnit.Framework;

namespace GarageSort.Domain.Tests
{
    public sealed class BoardStateTests
    {
        [Test]
        public void CreateRejectsDuplicateGarageIds()
        {
            var configurations = new[]
            {
                Config(1, 3, GarageState.Empty, null),
                Config(1, 3, GarageState.Empty, null)
            };

            var result = BoardState.Create(configurations);

            AssertFailure(result, DomainErrorCode.DuplicateGarageId);
        }

        [Test]
        public void CreateRejectsDuplicateCarIdsAcrossGarages()
        {
            var configurations = new[]
            {
                Config(1, 3, GarageState.MixedSource, null, new Car(7, CarColor.Red)),
                Config(2, 3, GarageState.MixedSource, null, new Car(7, CarColor.Blue))
            };

            var result = BoardState.Create(configurations);

            AssertFailure(result, DomainErrorCode.DuplicateCarId);
        }

        [Test]
        public void CreateRejectsInvalidCarColor()
        {
            var result = BoardState.Create(new[]
            {
                Config(1, 3, GarageState.MixedSource, null, new Car(1, (CarColor)999))
            });

            AssertFailure(result, DomainErrorCode.InvalidCarColor);
        }

        [Test]
        public void CreateRejectsInvalidAssignedColor()
        {
            var result = BoardState.Create(new[]
            {
                Config(1, 3, GarageState.Filling, (CarColor)999, new Car(1, CarColor.Red))
            });

            AssertFailure(result, DomainErrorCode.InvalidCarColor);
        }

        [Test]
        public void CreateRejectsUnsupportedLockedState()
        {
            var result = BoardState.Create(new[] { Config(1, 3, GarageState.Locked, null) });

            AssertFailure(result, DomainErrorCode.UnsupportedGarageState);
        }

        [Test]
        public void EmptyInitialConfigurationRequiresNoCarsAndNoColor()
        {
            AssertGarageConfigurationFailure(
                Config(1, 3, GarageState.Empty, null, new Car(1, CarColor.Red)),
                DomainErrorCode.InvalidInitialState);
            AssertGarageConfigurationFailure(
                Config(1, 3, GarageState.Empty, CarColor.Red),
                DomainErrorCode.InvalidInitialState);
        }

        [Test]
        public void MixedSourceInitialConfigurationRequiresCarsAndNoColor()
        {
            AssertGarageConfigurationFailure(
                Config(1, 3, GarageState.MixedSource, null),
                DomainErrorCode.InvalidInitialState);
            AssertGarageConfigurationFailure(
                Config(1, 3, GarageState.MixedSource, CarColor.Red, new Car(1, CarColor.Red)),
                DomainErrorCode.InvalidInitialState);
        }

        [Test]
        public void FillingInitialConfigurationRequiresMatchingAssignedColor()
        {
            AssertGarageConfigurationFailure(
                Config(1, 3, GarageState.Filling, null, new Car(1, CarColor.Red)),
                DomainErrorCode.InvalidInitialState);
            AssertGarageConfigurationFailure(
                Config(1, 3, GarageState.Filling, CarColor.Red, new Car(1, CarColor.Blue)),
                DomainErrorCode.InvalidInitialState);
        }

        [Test]
        public void CompletedInitialConfigurationRequiresCapacityUniformityAndMatchingAssignment()
        {
            AssertGarageConfigurationFailure(
                Config(1, 3, GarageState.Completed, CarColor.Red, new Car(1, CarColor.Red), new Car(2, CarColor.Red)),
                DomainErrorCode.InvalidInitialState);
            AssertGarageConfigurationFailure(
                Config(1, 2, GarageState.Completed, CarColor.Red, new Car(1, CarColor.Red), new Car(2, CarColor.Blue)),
                DomainErrorCode.InvalidInitialState);
            AssertGarageConfigurationFailure(
                Config(1, 2, GarageState.Completed, CarColor.Blue, new Car(1, CarColor.Red), new Car(2, CarColor.Red)),
                DomainErrorCode.InvalidInitialState);
        }

        [Test]
        public void FullUniformInitialFillingOrMixedSourceMustBeAuthoredCompleted()
        {
            AssertGarageConfigurationFailure(
                Config(1, 2, GarageState.Filling, CarColor.Red, new Car(1, CarColor.Red), new Car(2, CarColor.Red)),
                DomainErrorCode.InvalidInitialState);
            AssertGarageConfigurationFailure(
                Config(1, 2, GarageState.MixedSource, null, new Car(1, CarColor.Red), new Car(2, CarColor.Red)),
                DomainErrorCode.InvalidInitialState);
        }

        [Test]
        public void FailedBoardReceiveDoesNotMutateState()
        {
            var board = CreateBoard(
                Config(1, 3, GarageState.MixedSource, null, new Car(1, CarColor.Red), new Car(2, CarColor.Blue)),
                Config(2, 3, GarageState.Empty, null));
            var before = board.GetGarages();

            var result = board.TryReceive(1, new Car(3, CarColor.Blue));

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.ColorMismatch));
            AssertGaragesEqual(before, board.GetGarages());
        }

        [Test]
        public void BoardRejectsReceivingCarAlreadyPresentElsewhere()
        {
            var board = CreateBoard(
                Config(1, 3, GarageState.MixedSource, null, new Car(1, CarColor.Red)),
                Config(2, 3, GarageState.Empty, null));
            var before = board.GetGarages();

            var result = board.TryReceive(2, new Car(1, CarColor.Red));

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.DuplicateCarId));
            AssertGaragesEqual(before, board.GetGarages());
        }

        [Test]
        public void RestartRestoresExactInitialGarageStatesColorsCapacitiesAndQueueOrder()
        {
            var board = CreateBoard(
                Config(1, 5, GarageState.MixedSource, null,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Blue), new Car(3, CarColor.Green)),
                Config(2, 2, GarageState.Empty, null));

            Assert.That(board.ReleaseBatch(1).IsSuccess, Is.True);
            Assert.That(board.TryReceive(2, new Car(4, CarColor.Purple)).IsSuccess, Is.True);
            var restarted = board.Restart();

            var garageOne = restarted.GetGarage(1).Value;
            Assert.That(garageOne.Capacity, Is.EqualTo(5));
            Assert.That(garageOne.State, Is.EqualTo(GarageState.MixedSource));
            Assert.That(garageOne.AssignedColor, Is.Null);
            Assert.That(garageOne.Cars.Count, Is.EqualTo(3));
            Assert.That(garageOne.Cars[0].Id, Is.EqualTo(1));
            Assert.That(garageOne.Cars[1].Id, Is.EqualTo(2));
            Assert.That(garageOne.Cars[2].Id, Is.EqualTo(3));

            var garageTwo = restarted.GetGarage(2).Value;
            Assert.That(garageTwo.Capacity, Is.EqualTo(2));
            Assert.That(garageTwo.State, Is.EqualTo(GarageState.Empty));
            Assert.That(garageTwo.AssignedColor, Is.Null);
            Assert.That(garageTwo.Cars.Count, Is.Zero);
        }

        [Test]
        public void RestartedBoardDoesNotShareMutableQueuesWithPreviousSession()
        {
            var board = CreateBoard(
                Config(1, 4, GarageState.Filling, CarColor.Red,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Red)));

            var restarted = board.Restart();
            Assert.That(board.ReleaseBatch(1).IsSuccess, Is.True);

            Assert.That(board.GetGarage(1).Value.Cars.Count, Is.Zero);
            Assert.That(board.GetStagedCars().Count, Is.EqualTo(2));
            Assert.That(restarted.GetGarage(1).Value.Cars.Count, Is.EqualTo(2));
            Assert.That(restarted.GetGarage(1).Value.Cars[0].Id, Is.EqualTo(1));
        }

        [Test]
        public void GarageConfigurationCopiesInputCollection()
        {
            var sourceCars = new List<Car> { new Car(1, CarColor.Red) };
            var configuration = Config(1, 3, GarageState.MixedSource, null, sourceCars.ToArray());
            sourceCars.Add(new Car(2, CarColor.Blue));

            Assert.That(configuration.InitialCars.Count, Is.EqualTo(1));
            Assert.That(configuration.InitialCars[0].Id, Is.EqualTo(1));
        }

        [Test]
        public void GarageAndBoardSnapshotsDoNotExposeMutableCollections()
        {
            var board = CreateBoard(Config(1, 3, GarageState.Filling, CarColor.Red, new Car(1, CarColor.Red)));
            var snapshot = board.GetGarage(1).Value;
            var initial = board.InitialSnapshot;

            Assert.That(snapshot.Cars, Is.Not.Null);
            Assert.That(initial.Garages.Count, Is.EqualTo(1));
            Assert.Throws<System.NotSupportedException>(() => ((IList<GarageSnapshot>)initial.Garages).Clear());
            Assert.Throws<System.NotSupportedException>(() => ((IList<Car>)snapshot.Cars).Clear());
        }

        private static GarageConfiguration Config(int id, int capacity, GarageState state, CarColor? assignedColor, params Car[] cars)
        {
            return new GarageConfiguration(id, capacity, state, assignedColor, cars);
        }

        private static BoardState CreateBoard(params GarageConfiguration[] configurations)
        {
            var result = BoardState.Create(configurations);
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            return result.Value;
        }

        private static void AssertGarageConfigurationFailure(GarageConfiguration configuration, DomainErrorCode expectedCode)
        {
            var result = configuration.Validate();
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(expectedCode));
            Assert.That(result.Error.Message, Is.Not.Empty);
        }

        private static void AssertFailure(DomainResult<BoardState> result, DomainErrorCode expectedCode)
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(expectedCode));
            Assert.That(result.Error.Message, Is.Not.Empty);
        }

        private static void AssertGaragesEqual(IReadOnlyList<GarageSnapshot> expected, IReadOnlyList<GarageSnapshot> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (var garageIndex = 0; garageIndex < expected.Count; garageIndex++)
            {
                var expectedGarage = expected[garageIndex];
                var actualGarage = actual[garageIndex];
                Assert.That(actualGarage.GarageId, Is.EqualTo(expectedGarage.GarageId));
                Assert.That(actualGarage.Capacity, Is.EqualTo(expectedGarage.Capacity));
                Assert.That(actualGarage.State, Is.EqualTo(expectedGarage.State));
                Assert.That(actualGarage.AssignedColor, Is.EqualTo(expectedGarage.AssignedColor));
                Assert.That(actualGarage.Cars.Count, Is.EqualTo(expectedGarage.Cars.Count));
                for (var carIndex = 0; carIndex < expectedGarage.Cars.Count; carIndex++)
                {
                    Assert.That(actualGarage.Cars[carIndex].Id, Is.EqualTo(expectedGarage.Cars[carIndex].Id));
                    Assert.That(actualGarage.Cars[carIndex].Color, Is.EqualTo(expectedGarage.Cars[carIndex].Color));
                }
            }
        }
    }
}
