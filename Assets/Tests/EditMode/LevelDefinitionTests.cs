using System.Collections.Generic;
using GarageSort.Application;
using GarageSort.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GarageSort.Domain.Tests
{
    public sealed class LevelDefinitionTests
    {
        private const string LevelFolder = "Assets/GameContent/Levels";

        [Test]
        public void AllThreeAuthoredLevelAssetsLoadAndPassStructuralValidation()
        {
            var levels = LoadLevels();
            Assert.That(levels.Length, Is.EqualTo(3));

            AssertLevelShape(levels[0], 3, 12, 6, 6, 30, 0);
            AssertLevelShape(levels[1], 4, 16, 10, 10, 56, 0);
            AssertLevelShape(levels[2], 5, 20, 10, 14, 90, 1);

            foreach (var level in levels)
            {
                var build = level.BuildRuntimeBoard();
                Assert.That(build.IsSuccess, Is.True, build.IsSuccess ? string.Empty : build.Error.Message);
                Assert.That(build.Value.HasActiveTransfer, Is.False);
                Assert.That(build.Value.IsWon, Is.False);
                Assert.That(level.WinningTransferCount, Is.EqualTo(level.CarCount));
                Assert.That(level.RouteCount, Is.EqualTo(level.GarageCount * (level.GarageCount - 1)));
            }
        }

        [Test]
        public void EveryWinningSequenceCompletesThroughTransferCoordinatorAndRestartRestoresExactBoard()
        {
            foreach (var level in LoadLevels())
            {
                var build = level.BuildRuntimeBoard();
                Assert.That(build.IsSuccess, Is.True, build.IsSuccess ? string.Empty : build.Error.Message);
                var initialBoard = build.Value;
                var initialSnapshot = initialBoard.InitialSnapshot;
                var coordinator = new TransferCoordinator(initialBoard);

                for (var i = 0; i < level.WinningTransfers.Count; i++)
                {
                    var step = level.WinningTransfers[i];
                    var begin = coordinator.BeginTransfer(step.SourceGarageId, step.DestinationGarageId);
                    Assert.That(begin.IsSuccess, Is.True,
                        $"{level.DisplayName}, transfer {i} begin failed: {(begin.IsSuccess ? string.Empty : begin.Error.Message)}");
                    Assert.That(begin.Value.Car.Id, Is.EqualTo(step.ExpectedCarId),
                        $"{level.DisplayName}, transfer {i} selected the wrong exit-nearest car.");
                    Assert.That(coordinator.Board.GetReservedCapacity(step.DestinationGarageId).Value, Is.EqualTo(1));

                    var complete = coordinator.CompleteTransfer(begin.Value.OperationId);
                    Assert.That(complete.IsSuccess, Is.True,
                        $"{level.DisplayName}, transfer {i} completion failed: {(complete.IsSuccess ? string.Empty : complete.Error.Message)}");
                    Assert.That(coordinator.Board.GetReservedCapacity(step.DestinationGarageId).Value, Is.Zero);
                    Assert.That(coordinator.ActiveTransfer, Is.Null);
                }

                Assert.That(coordinator.Board.HasActiveTransfer, Is.False);
                Assert.That(coordinator.Board.IsWon, Is.True, $"{level.DisplayName} did not reach its win condition.");
                AssertGoalsCompleted(level, coordinator.Board);
                AssertNoReservations(level, coordinator.Board);

                coordinator.Restart();
                Assert.That(coordinator.Board.HasActiveTransfer, Is.False);
                Assert.That(coordinator.Board.IsWon, Is.False);
                AssertBoardMatchesSnapshot(coordinator.Board.GetGarages(), initialSnapshot.Garages);
                AssertNoReservations(level, coordinator.Board);
            }
        }

        [Test]
        public void LevelThreeGateBlocksAuthoredRouteUntilUnlockGarageCompletes()
        {
            var level = LoadLevels()[2];
            var coordinator = new TransferCoordinator(level.BuildRuntimeBoard().Value);
            var gateId = level.TrafficGates[0].GateId;

            Assert.That(coordinator.Board.IsTrafficGateOpen(gateId).Value, Is.False);
            var gateSegmentId = level.TrafficGates[0].SegmentId;
            foreach (var route in level.Routes)
                if (route.SourceGarageId == 5)
                    Assert.That(route.OrderedSegmentIds, Does.Contain(gateSegmentId),
                        $"Garage 5 route to {route.DestinationGarageId} must cross the closed gate.");

            var garageFiveGoalDestinations = new[] { 101, 102, 103, 104, 105 };
            foreach (var destinationId in garageFiveGoalDestinations)
            {
                var blocked = coordinator.BeginTransfer(5, destinationId);
                Assert.That(blocked.IsSuccess, Is.False,
                    $"Garage 5 route to {destinationId} should be gated before garage 101 completes.");
                Assert.That(blocked.Error.Code, Is.EqualTo(DomainErrorCode.RoadBlocked));
                Assert.That(coordinator.Board.HasActiveTransfer, Is.False);
                Assert.That(coordinator.Board.GetGarage(5).Value.Cars[0].Id, Is.EqualTo(17));
                Assert.That(coordinator.Board.GetReservedCapacity(destinationId).Value, Is.Zero);
            }

            var levelThree = level.WinningTransfers;
            for (var i = 0; i < 4; i++)
            {
                var step = levelThree[i];
                var begin = coordinator.BeginTransfer(step.SourceGarageId, step.DestinationGarageId);
                Assert.That(begin.IsSuccess, Is.True, begin.IsSuccess ? string.Empty : begin.Error.Message);
                Assert.That(begin.Value.Car.Id, Is.EqualTo(step.ExpectedCarId));
                Assert.That(coordinator.CompleteTransfer(begin.Value.OperationId).IsSuccess, Is.True);
            }

            Assert.That(coordinator.Board.GetGarage(101).Value.State, Is.EqualTo(GarageState.Completed));
            Assert.That(coordinator.Board.IsTrafficGateOpen(gateId).Value, Is.True);
            var nowOpen = coordinator.BeginTransfer(5, 105);
            Assert.That(nowOpen.IsSuccess, Is.True, nowOpen.IsSuccess ? string.Empty : nowOpen.Error.Message);
            Assert.That(nowOpen.Value.Route.OrderedSegmentIds, Does.Contain(level.TrafficGates[0].SegmentId));
            Assert.That(coordinator.CompleteTransfer(nowOpen.Value.OperationId).IsSuccess, Is.True);

            coordinator.Restart();
            Assert.That(coordinator.Board.IsTrafficGateOpen(gateId).Value, Is.False);
        }

        [Test]
        public void LevelDefinitionRejectsInvalidInitialAssignedColorCapacityAndIdentifiers()
        {
            var source = LoadLevels()[0];
            var invalidColor = Object.Instantiate(source);
            var colorData = new SerializedObject(invalidColor);
            var garages = colorData.FindProperty("_garages");
            var emptyGoal = FindGarage(garages, 101);
            emptyGoal.FindPropertyRelative("_hasAssignedColor").boolValue = true;
            emptyGoal.FindPropertyRelative("_assignedColor").enumValueIndex = (int)CarColor.Red;
            colorData.ApplyModifiedPropertiesWithoutUndo();
            var colorResult = invalidColor.BuildRuntimeBoard();
            Assert.That(colorResult.IsSuccess, Is.False);
            Assert.That(colorResult.Error.Code, Is.EqualTo(DomainErrorCode.InvalidInitialState));
            Object.DestroyImmediate(invalidColor);

            var invalidCapacity = Object.Instantiate(source);
            var capacityData = new SerializedObject(invalidCapacity);
            FindGarage(capacityData.FindProperty("_garages"), 101)
                .FindPropertyRelative("_capacity").intValue = 0;
            capacityData.ApplyModifiedPropertiesWithoutUndo();
            var capacityResult = invalidCapacity.BuildRuntimeBoard();
            Assert.That(capacityResult.IsSuccess, Is.False);
            Assert.That(capacityResult.Error.Code, Is.EqualTo(DomainErrorCode.InvalidCapacity));
            Object.DestroyImmediate(invalidCapacity);

            var invalidCarId = Object.Instantiate(source);
            var carIdData = new SerializedObject(invalidCarId);
            FindGarage(carIdData.FindProperty("_garages"), 1)
                .FindPropertyRelative("_initialCars").GetArrayElementAtIndex(0)
                .FindPropertyRelative("_id").intValue = 0;
            carIdData.ApplyModifiedPropertiesWithoutUndo();
            var carIdResult = invalidCarId.BuildRuntimeBoard();
            Assert.That(carIdResult.IsSuccess, Is.False);
            Assert.That(carIdResult.Error.Code, Is.EqualTo(DomainErrorCode.InvalidCar));
            Object.DestroyImmediate(invalidCarId);

            var invalidNodeId = Object.Instantiate(source);
            var nodeIdData = new SerializedObject(invalidNodeId);
            nodeIdData.FindProperty("_roadNodes").GetArrayElementAtIndex(0)
                .FindPropertyRelative("_id").intValue = 0;
            nodeIdData.ApplyModifiedPropertiesWithoutUndo();
            var nodeIdResult = invalidNodeId.BuildRuntimeBoard();
            Assert.That(nodeIdResult.IsSuccess, Is.False);
            Assert.That(nodeIdResult.Error.Code, Is.EqualTo(DomainErrorCode.InvalidRoadConfiguration));
            Object.DestroyImmediate(invalidNodeId);
        }

        private static LevelDefinition[] LoadLevels()
        {
            var levels = new[]
            {
                AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelFolder + "/Level01_FirstParking.asset"),
                AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelFolder + "/Level02_ExpandedRouting.asset"),
                AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelFolder + "/Level03_TrafficControl.asset")
            };
            for (var i = 0; i < levels.Length; i++)
                Assert.That(levels[i], Is.Not.Null, $"Level asset {i + 1} did not load from {LevelFolder}.");
            return levels;
        }

        private static void AssertLevelShape(LevelDefinition level, int colors, int cars,
            int nodes, int segments, int routes, int gates)
        {
            Assert.That(level.ColorCount, Is.EqualTo(colors), level.DisplayName);
            Assert.That(level.CarCount, Is.EqualTo(cars), level.DisplayName);
            Assert.That(level.RoadNodeCount, Is.EqualTo(nodes), level.DisplayName);
            Assert.That(level.RoadSegmentCount, Is.EqualTo(segments), level.DisplayName);
            Assert.That(level.RouteCount, Is.EqualTo(routes), level.DisplayName);
            Assert.That(level.TrafficGateCount, Is.EqualTo(gates), level.DisplayName);
            Assert.That(level.Goals.Count, Is.EqualTo(colors), level.DisplayName);
            Assert.That(level.GarageConnections.Count, Is.EqualTo(level.GarageCount), level.DisplayName);
        }

        private static SerializedProperty FindGarage(SerializedProperty garages, int garageId)
        {
            for (var i = 0; i < garages.arraySize; i++)
            {
                var element = garages.GetArrayElementAtIndex(i);
                if (element.FindPropertyRelative("_garageId").intValue == garageId)
                    return element;
            }
            Assert.Fail($"Garage {garageId} was not found in serialized level data.");
            return null;
        }

        private static void AssertGoalsCompleted(LevelDefinition level, BoardState board)
        {
            foreach (var goal in level.Goals)
            {
                var garage = board.GetGarage(goal.GarageId).Value;
                Assert.That(garage.State, Is.EqualTo(GarageState.Completed), level.DisplayName);
                Assert.That(garage.AssignedColor, Is.EqualTo(goal.Color), level.DisplayName);
                Assert.That(garage.Capacity, Is.EqualTo(goal.Capacity), level.DisplayName);
                Assert.That(garage.Cars.Count, Is.EqualTo(goal.Capacity), level.DisplayName);
                foreach (var car in garage.Cars)
                    Assert.That(car.Color, Is.EqualTo(goal.Color), level.DisplayName);
            }
        }

        private static void AssertNoReservations(LevelDefinition level, BoardState board)
        {
            foreach (var garage in level.Garages)
                Assert.That(board.GetReservedCapacity(garage.GarageId).Value, Is.Zero,
                    $"{level.DisplayName}, garage {garage.GarageId} has a remaining reservation.");
        }

        private static void AssertBoardMatchesSnapshot(IReadOnlyList<GarageSnapshot> actual,
            IReadOnlyList<GarageSnapshot> expected)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (var i = 0; i < expected.Count; i++)
            {
                Assert.That(actual[i].GarageId, Is.EqualTo(expected[i].GarageId));
                Assert.That(actual[i].Capacity, Is.EqualTo(expected[i].Capacity));
                Assert.That(actual[i].State, Is.EqualTo(expected[i].State));
                Assert.That(actual[i].AssignedColor, Is.EqualTo(expected[i].AssignedColor));
                Assert.That(actual[i].Cars.Count, Is.EqualTo(expected[i].Cars.Count));
                for (var carIndex = 0; carIndex < expected[i].Cars.Count; carIndex++)
                {
                    Assert.That(actual[i].Cars[carIndex].Id, Is.EqualTo(expected[i].Cars[carIndex].Id));
                    Assert.That(actual[i].Cars[carIndex].Color, Is.EqualTo(expected[i].Cars[carIndex].Color));
                }
            }
        }
    }
}
