using System.Collections.Generic;
using GarageSort.Application;
using NUnit.Framework;
using UnityEditor;

namespace GarageSort.Domain.Tests
{
    public sealed class BatchReleaseTests
    {
        [Test]
        public void ReleaseBatchMovesSingleExitCarWithItsIdentity()
        {
            var board = CreateBoard(Config(1, 4, 4, GarageState.MixedSource, null,
                new Car(11, CarColor.Red), new Car(12, CarColor.Blue)));

            var result = board.ReleaseBatch(1);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            AssertCars(result.Value.Cars, 11);
            Assert.That(board.GetGarage(1).Value.Cars.Count, Is.EqualTo(1));
            Assert.That(board.GetGarage(1).Value.Cars[0].Id, Is.EqualTo(12));
            AssertOwnership(board, 11, 12);
        }

        [Test]
        public void ReleaseBatchStopsAtFirstDifferentColorAndPreservesDeeperQueueOrder()
        {
            var board = CreateBoard(Config(1, 6, 4, GarageState.MixedSource, null,
                new Car(1, CarColor.Red), new Car(2, CarColor.Red), new Car(3, CarColor.Red),
                new Car(4, CarColor.Blue), new Car(5, CarColor.Green), new Car(6, CarColor.Blue)));

            var result = board.ReleaseBatch(1);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            AssertCars(result.Value.Cars, 1, 2, 3);
            AssertGarageQueue(board, 1, GarageState.MixedSource, null, 4, 5, 6);
            AssertOwnership(board, 1, 2, 3, 4, 5, 6);
        }

        [Test]
        public void FullMixedSourceReleasesWholeExitRunUpToConfiguredStagingCapacity()
        {
            var board = CreateBoard(Config(1, 5, 4, GarageState.MixedSource, null,
                new Car(1, CarColor.Red), new Car(2, CarColor.Red), new Car(3, CarColor.Red),
                new Car(4, CarColor.Red), new Car(5, CarColor.Blue)));

            var result = board.ReleaseBatch(1);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            AssertCars(result.Value.Cars, 1, 2, 3, 4);
            Assert.That(board.GetStagedCarCount(1).Value, Is.EqualTo(4));
            AssertGarageQueue(board, 1, GarageState.MixedSource, null, 5);
            AssertOwnership(board, 1, 2, 3, 4, 5);
        }

        [Test]
        public void InsufficientStagingCapacityRejectsCompleteBatchWithoutMutation()
        {
            var board = CreateBoard(Config(1, 5, 3, GarageState.MixedSource, null,
                new Car(1, CarColor.Red), new Car(2, CarColor.Red), new Car(3, CarColor.Red),
                new Car(4, CarColor.Red), new Car(5, CarColor.Blue)),
                Config(2, 2, 2, GarageState.MixedSource, null, new Car(6, CarColor.Green)));
            var before = board.GetGarage(1).Value;

            var result = board.ReleaseBatch(1);

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.InsufficientStagingCapacity));
            AssertGarageMatches(before, board.GetGarage(1).Value);
            Assert.That(board.GetStagedCars().Count, Is.Zero);
            AssertOwnership(board, 1, 2, 3, 4, 5, 6);

            var next = board.ReleaseBatch(2);
            Assert.That(next.IsSuccess, Is.True);
            Assert.That(next.Value.BatchId, Is.EqualTo(1));
            Assert.That(next.Value.Cars[0].ReleaseSequence, Is.EqualTo(1));
        }

        [Test]
        public void DifferentGaragesCanReleaseBatchesWithStableBatchAndReleaseOrder()
        {
            var board = CreateBoard(
                Config(1, 4, 4, GarageState.MixedSource, null,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Red), new Car(3, CarColor.Blue)),
                Config(2, 3, 4, GarageState.MixedSource, null,
                    new Car(4, CarColor.Green), new Car(5, CarColor.Green)));

            var first = board.ReleaseBatch(1);
            var second = board.ReleaseBatch(2);

            Assert.That(first.IsSuccess, Is.True);
            Assert.That(second.IsSuccess, Is.True);
            Assert.That(first.Value.BatchId, Is.EqualTo(1));
            Assert.That(second.Value.BatchId, Is.EqualTo(2));
            AssertCars(first.Value.Cars, 1, 2);
            AssertCars(second.Value.Cars, 4, 5);
            var staged = board.GetStagedCars();
            Assert.That(staged.Count, Is.EqualTo(4));
            for (var i = 0; i < staged.Count; i++)
                Assert.That(staged[i].ReleaseSequence, Is.EqualTo(i + 1));
            Assert.That(staged[0].BatchOrder, Is.Zero);
            Assert.That(staged[1].BatchOrder, Is.EqualTo(1));
            Assert.That(staged[2].BatchOrder, Is.Zero);
            Assert.That(staged[3].BatchOrder, Is.EqualTo(1));
            AssertOwnership(board, 1, 2, 3, 4, 5);
        }

        [Test]
        public void StagedCarCannotAlsoBeReceivedIntoAGarage()
        {
            var board = CreateBoard(
                Config(1, 3, 2, GarageState.MixedSource, null, new Car(11, CarColor.Red)),
                Config(2, 3, 2, GarageState.Empty, null));
            Assert.That(board.ReleaseBatch(1).IsSuccess, Is.True);

            var duplicate = board.TryReceive(2, new Car(11, CarColor.Red));

            Assert.That(duplicate.IsSuccess, Is.False);
            Assert.That(duplicate.Error.Code, Is.EqualTo(DomainErrorCode.DuplicateCarId));
            Assert.That(board.GetGarage(2).Value.Cars.Count, Is.Zero);
            AssertOwnership(board, 11);
        }

        [Test]
        public void FillingBatchEmptiesGarageAndClearsAssignedColor()
        {
            var board = CreateBoard(Config(1, 5, 3, GarageState.Filling, CarColor.Blue,
                new Car(1, CarColor.Blue), new Car(2, CarColor.Blue), new Car(3, CarColor.Blue)));

            var result = board.ReleaseBatch(1);

            Assert.That(result.IsSuccess, Is.True);
            AssertCars(result.Value.Cars, 1, 2, 3);
            AssertGarageQueue(board, 1, GarageState.Empty, null);
        }

        [Test]
        public void CompletedGarageRejectsBatchReleaseWithoutMutation()
        {
            var board = CreateBoard(Config(1, 2, 2, GarageState.Completed, CarColor.Red,
                new Car(1, CarColor.Red), new Car(2, CarColor.Red)));
            var before = board.GetGarage(1).Value;

            var result = board.ReleaseBatch(1);

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.GarageCompleted));
            AssertGarageMatches(before, board.GetGarage(1).Value);
            Assert.That(board.GetStagedCars().Count, Is.Zero);
        }

        [Test]
        public void RestartRestoresExactGarageQueuesAndClearsStagingAndSequences()
        {
            var board = CreateBoard(
                Config(1, 4, 2, GarageState.Filling, CarColor.Red,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Red)),
                Config(2, 4, 3, GarageState.MixedSource, null,
                    new Car(3, CarColor.Blue), new Car(4, CarColor.Green)));
            var original = board.GetGarages();
            Assert.That(board.ReleaseBatch(1).IsSuccess, Is.True);
            Assert.That(board.ReleaseBatch(2).IsSuccess, Is.True);

            var restarted = board.Restart();

            Assert.That(restarted.GetStagedCars().Count, Is.Zero);
            AssertGarageQueue(restarted, 1, GarageState.Filling, CarColor.Red, 1, 2);
            AssertGarageQueue(restarted, 2, GarageState.MixedSource, null, 3, 4);
            for (var i = 0; i < original.Count; i++)
                AssertGarageMatches(original[i], restarted.GetGarage(original[i].GarageId).Value);
            Assert.That(restarted.GetGarage(1).Value.ReleaseStagingCapacity, Is.EqualTo(2));
            var nextBatch = restarted.ReleaseBatch(1);
            Assert.That(nextBatch.IsSuccess, Is.True);
            Assert.That(nextBatch.Value.BatchId, Is.EqualTo(1));
            Assert.That(nextBatch.Value.Cars[0].ReleaseSequence, Is.EqualTo(1));
        }

        [Test]
        public void ApplicationReleaseServiceExposesOnlyBatchRelease()
        {
            var releaseService = new GarageReleaseService(CreateBoard(Config(7, 3, 2,
                GarageState.MixedSource, null, new Car(70, CarColor.Purple), new Car(71, CarColor.Blue))));

            var result = releaseService.ReleaseBatch(7);

            Assert.That(result.IsSuccess, Is.True);
            AssertCars(result.Value.Cars, 70);
            Assert.That(releaseService.Board.GetStagedCars()[0].SourceGarageId, Is.EqualTo(7));
        }

        [Test]
        public void StagingCapacityMustBePositiveAndIsConfigurablePerGarage()
        {
            var invalid = new GarageConfiguration(1, 3, GarageState.Empty, null,
                new Car[0], 0).Validate();
            var board = CreateBoard(
                Config(1, 3, 2, GarageState.Empty, null),
                Config(2, 3, 6, GarageState.Empty, null));

            Assert.That(invalid.IsSuccess, Is.False);
            Assert.That(invalid.Error.Code, Is.EqualTo(DomainErrorCode.InvalidCapacity));
            Assert.That(board.GetGarage(1).Value.ReleaseStagingCapacity, Is.EqualTo(2));
            Assert.That(board.GetGarage(2).Value.ReleaseStagingCapacity, Is.EqualTo(6));
        }

        [Test]
        public void AuthoredLevelsUseConfiguredStagingCapacityFour()
        {
            var levels = new[]
            {
                AssetDatabase.LoadAssetAtPath<GarageSort.Data.LevelDefinition>("Assets/GameContent/Levels/Level01_FirstParking.asset"),
                AssetDatabase.LoadAssetAtPath<GarageSort.Data.LevelDefinition>("Assets/GameContent/Levels/Level02_ExpandedRouting.asset"),
                AssetDatabase.LoadAssetAtPath<GarageSort.Data.LevelDefinition>("Assets/GameContent/Levels/Level03_TrafficControl.asset")
            };
            foreach (var level in levels)
            {
                Assert.That(level, Is.Not.Null);
                var board = level.BuildRuntimeBoard();
                Assert.That(board.IsSuccess, Is.True, board.IsSuccess ? string.Empty : board.Error.Message);
                foreach (var garage in board.Value.GetGarages())
                    Assert.That(garage.ReleaseStagingCapacity, Is.EqualTo(4),
                        $"Level {level.LevelId}, garage {garage.GarageId}");
            }
        }

        private static GarageConfiguration Config(int id, int capacity, int stagingCapacity,
            GarageState state, CarColor? assignedColor, params Car[] cars) =>
            new GarageConfiguration(id, capacity, state, assignedColor, cars, stagingCapacity);

        private static BoardState CreateBoard(params GarageConfiguration[] configurations)
        {
            var result = BoardState.Create(configurations);
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            return result.Value;
        }

        private static void AssertCars(IReadOnlyList<StagedCarSnapshot> actual, params int[] expectedIds)
        {
            Assert.That(actual.Count, Is.EqualTo(expectedIds.Length));
            for (var i = 0; i < expectedIds.Length; i++)
                Assert.That(actual[i].Car.Id, Is.EqualTo(expectedIds[i]));
        }

        private static void AssertGarageQueue(BoardState board, int garageId, GarageState state,
            CarColor? color, params int[] ids)
        {
            var garage = board.GetGarage(garageId).Value;
            Assert.That(garage.State, Is.EqualTo(state));
            Assert.That(garage.AssignedColor, Is.EqualTo(color));
            Assert.That(garage.Cars.Count, Is.EqualTo(ids.Length));
            for (var i = 0; i < ids.Length; i++) Assert.That(garage.Cars[i].Id, Is.EqualTo(ids[i]));
        }

        private static void AssertGarageMatches(GarageSnapshot expected, GarageSnapshot actual)
        {
            Assert.That(actual.GarageId, Is.EqualTo(expected.GarageId));
            Assert.That(actual.Capacity, Is.EqualTo(expected.Capacity));
            Assert.That(actual.ReleaseStagingCapacity, Is.EqualTo(expected.ReleaseStagingCapacity));
            Assert.That(actual.State, Is.EqualTo(expected.State));
            Assert.That(actual.AssignedColor, Is.EqualTo(expected.AssignedColor));
            Assert.That(actual.Cars.Count, Is.EqualTo(expected.Cars.Count));
            for (var i = 0; i < expected.Cars.Count; i++)
            {
                Assert.That(actual.Cars[i].Id, Is.EqualTo(expected.Cars[i].Id));
                Assert.That(actual.Cars[i].Color, Is.EqualTo(expected.Cars[i].Color));
            }
        }

        private static void AssertOwnership(BoardState board, params int[] expectedIds)
        {
            var counts = new Dictionary<int, int>();
            foreach (var garage in board.GetGarages())
                foreach (var car in garage.Cars)
                    counts[car.Id] = counts.TryGetValue(car.Id, out var count) ? count + 1 : 1;
            foreach (var staged in board.GetStagedCars())
                counts[staged.Car.Id] = counts.TryGetValue(staged.Car.Id, out var count) ? count + 1 : 1;

            Assert.That(counts.Count, Is.EqualTo(expectedIds.Length));
            for (var i = 0; i < expectedIds.Length; i++)
            {
                Assert.That(counts.ContainsKey(expectedIds[i]), Is.True, "Missing car " + expectedIds[i]);
                Assert.That(counts[expectedIds[i]], Is.EqualTo(1), "Car must have exactly one owner: " + expectedIds[i]);
            }
        }
    }
}
