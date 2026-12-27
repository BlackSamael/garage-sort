using System.Linq;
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
        public void AllAuthoredLevelAssetsLoadAndPassStructuralValidation()
        {
            var levels = LoadLevels();
            Assert.That(levels.Length, Is.EqualTo(3));
            AssertLevelShape(levels[0], 3, 12, 6, 6, 6, 0);
            AssertLevelShape(levels[1], 4, 16, 10, 10, 12, 0);
            AssertLevelShape(levels[2], 5, 20, 10, 14, 20, 1);
            foreach (var level in levels)
            {
                var board = level.BuildRuntimeBoard();
                Assert.That(board.IsSuccess, Is.True, board.IsSuccess ? string.Empty : board.Error.Message);
                Assert.That(board.Value.GetStagedCars().Count, Is.Zero);
                Assert.That(board.Value.IsWon, Is.False);
                foreach (var garage in board.Value.GetGarages())
                    Assert.That(garage.ReleaseStagingCapacity, Is.EqualTo(4));
            }
        }

        [Test]
        public void ProductionLayoutsAndDifficultyHaveConcreteDifferences()
        {
            var levels = LoadLevels();
            for (int i = 0; i < levels.Length; i++)
            {
                Assert.That(levels[i].RoadNodes.All(n => n.HasPosition), Is.True);
                Assert.That(levels[i].RoadNodes.Select(n => n.Position).Distinct().Count(),
                    Is.EqualTo(levels[i].RoadNodeCount));
                if (i == 0) continue;
                Assert.That(levels[i].ColorCount, Is.GreaterThan(levels[i - 1].ColorCount));
                Assert.That(levels[i].RoadSegmentCount, Is.GreaterThan(levels[i - 1].RoadSegmentCount));
                Assert.That(levels[i].WinningTaps.Count, Is.GreaterThan(levels[i - 1].WinningTaps.Count));
            }
            Assert.That(levels[2].TrafficGateCount, Is.GreaterThan(0));
            Assert.That(levels[0].TrafficGateCount + levels[1].TrafficGateCount, Is.Zero);
        }

        [Test]
        public void RejectsPartialAndDuplicateAuthoredNodePositions()
        {
            var invalid = Object.Instantiate(LoadLevels()[0]);
            var data = new SerializedObject(invalid);
            var nodes = data.FindProperty("_roadNodes");
            nodes.GetArrayElementAtIndex(0).FindPropertyRelative("_hasPosition").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(invalid.BuildRuntimeBoard().IsSuccess, Is.False);
            nodes.GetArrayElementAtIndex(0).FindPropertyRelative("_hasPosition").boolValue = true;
            nodes.GetArrayElementAtIndex(0).FindPropertyRelative("_position").vector2Value =
                nodes.GetArrayElementAtIndex(1).FindPropertyRelative("_position").vector2Value;
            data.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(invalid.BuildRuntimeBoard().IsSuccess, Is.False);
            Object.DestroyImmediate(invalid);
        }

        [Test]
        public void LevelThreeGarageFiveRoutesAllCrossConfiguredGate()
        {
            var level = LoadLevels()[2];
            var board = level.BuildRuntimeBoard().Value;
            var gate = level.TrafficGates[0];
            Assert.That(board.IsTrafficGateOpen(gate.GateId).Value, Is.False);
            foreach (var route in level.Routes)
                if (route.SourceGarageId == 5)
                    Assert.That(route.OrderedSegmentIds, Does.Contain(gate.SegmentId),
                        $"Garage 5 route to {route.DestinationGarageId} must cross the gate.");
            Assert.That(board.ReleaseBatch(5).IsSuccess, Is.True);
            Assert.That(board.GetStagedCarCount(5).Value, Is.EqualTo(2));
            Assert.That(board.GetGarage(5).Value.Cars.Count, Is.EqualTo(2));
            Assert.That(board.IsTrafficGateOpen(gate.GateId).Value, Is.False,
                "Batch release does not complete the unlock garage or open the gate.");
        }

        [Test]
        public void RejectsGarageCountDifferentFromActualCarColors()
        {
            var invalid = Object.Instantiate(LoadLevels()[0]);
            var data = new SerializedObject(invalid);
            var garages = data.FindProperty("_garages");
            for (int i = 0; i < garages.arraySize; i++)
            {
                var cars = garages.GetArrayElementAtIndex(i).FindPropertyRelative("_initialCars");
                for (int j = 0; j < cars.arraySize; j++)
                {
                    var color = cars.GetArrayElementAtIndex(j).FindPropertyRelative("_color");
                    if (color.enumValueIndex == (int)CarColor.Green)
                    {
                        int id = cars.GetArrayElementAtIndex(j).FindPropertyRelative("_id").intValue;
                        color.enumValueIndex = (int)(id == 5 ? CarColor.Blue : CarColor.Red);
                    }
                }
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            var result = invalid.BuildRuntimeBoard();
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Message, Does.Contain("one garage per distinct car color"));
            Object.DestroyImmediate(invalid);
        }

        [Test]
        public void LevelDefinitionRejectsInvalidInitialAssignedColorCapacityAndIdentifiers()
        {
            var source = LoadLevels()[0];
            var invalidColor = Object.Instantiate(source);
            var colorData = new SerializedObject(invalidColor);
            var mixedGarage = FindGarage(colorData.FindProperty("_garages"), 1);
            mixedGarage.FindPropertyRelative("_hasAssignedColor").boolValue = true;
            mixedGarage.FindPropertyRelative("_assignedColor").enumValueIndex = (int)CarColor.Red;
            colorData.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(invalidColor.BuildRuntimeBoard().Error.Code, Is.EqualTo(DomainErrorCode.InvalidInitialState));
            Object.DestroyImmediate(invalidColor);

            var invalidCapacity = Object.Instantiate(source);
            var capacityData = new SerializedObject(invalidCapacity);
            FindGarage(capacityData.FindProperty("_garages"), 1).FindPropertyRelative("_capacity").intValue = 0;
            capacityData.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(invalidCapacity.BuildRuntimeBoard().Error.Code, Is.EqualTo(DomainErrorCode.InvalidCapacity));
            Object.DestroyImmediate(invalidCapacity);

            var invalidCarId = Object.Instantiate(source);
            var carData = new SerializedObject(invalidCarId);
            FindGarage(carData.FindProperty("_garages"), 1).FindPropertyRelative("_initialCars")
                .GetArrayElementAtIndex(0).FindPropertyRelative("_id").intValue = 0;
            carData.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(invalidCarId.BuildRuntimeBoard().Error.Code, Is.EqualTo(DomainErrorCode.InvalidCar));
            Object.DestroyImmediate(invalidCarId);
        }

        private static LevelDefinition[] LoadLevels()
        {
            var levels = new[]
            {
                AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelFolder + "/Level01_FirstParking.asset"),
                AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelFolder + "/Level02_ExpandedRouting.asset"),
                AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelFolder + "/Level03_TrafficControl.asset")
            };
            foreach (var level in levels) Assert.That(level, Is.Not.Null);
            return levels;
        }

        private static void AssertLevelShape(LevelDefinition level, int colors, int cars,
            int nodes, int segments, int routes, int gates)
        {
            Assert.That(level.ColorCount, Is.EqualTo(colors));
            Assert.That(level.GarageCount, Is.EqualTo(colors));
            Assert.That(level.Garages.SelectMany(g => g.InitialCars).Select(c => c.Color).Distinct().Count(), Is.EqualTo(colors));
            Assert.That(level.Garages.SelectMany(g => g.InitialCars).Select(c => c.Id).Distinct().Count(), Is.EqualTo(cars));
            Assert.That(level.CarCount, Is.EqualTo(cars));
            Assert.That(level.RoadNodeCount, Is.EqualTo(nodes));
            Assert.That(level.RoadSegmentCount, Is.EqualTo(segments));
            Assert.That(level.RouteCount, Is.EqualTo(routes));
            Assert.That(level.TrafficGateCount, Is.EqualTo(gates));
            Assert.That(level.Goals.Count, Is.EqualTo(colors));
            Assert.That(level.GarageConnections.Count, Is.EqualTo(level.GarageCount));
            var ids = level.Garages.Select(g => g.GarageId).ToHashSet();
            Assert.That(level.GarageConnections.All(c => ids.Contains(c.GarageId)), Is.True);
            Assert.That(level.Circulation.All(c => ids.Contains(c.SourceGarageId) &&
                c.Encounters.All(e => ids.Contains(e.GarageId))), Is.True);
            Assert.That(level.TrafficGates.All(g => ids.Contains(g.UnlockGarageId)), Is.True);
            Assert.That(level.Goals.Select(g => g.GarageId).Distinct().Count(), Is.EqualTo(colors));
            Assert.That(level.Goals.Select(g => g.Color).Distinct().Count(), Is.EqualTo(colors));
        }

        private static SerializedProperty FindGarage(SerializedProperty garages, int garageId)
        {
            for (var i = 0; i < garages.arraySize; i++)
            {
                var element = garages.GetArrayElementAtIndex(i);
                if (element.FindPropertyRelative("_garageId").intValue == garageId) return element;
            }
            Assert.Fail($"Garage {garageId} was not found.");
            return null;
        }
    }
}
