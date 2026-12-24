using System.Collections;
using GarageSort.Data;
using GarageSort.Domain;
using GarageSort.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GarageSort.Presentation.Tests
{
    public sealed class GameplayPresentationTests
    {
        [UnityTest]
        public IEnumerator ThemeAndParkingViewsMatchTheAuthoredQueues()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            var colors = new System.Collections.Generic.HashSet<Color>();
            foreach (CarColor color in System.Enum.GetValues(typeof(CarColor)))
            {
                var tint = game.Theme.For(color);
                Assert.That(tint.a, Is.Positive);
                Assert.That(colors.Add(tint), Is.True);
            }
            AssertParking(game);
            var camera = Camera.main;
            foreach (float aspect in new[] {720f/1280,1080f/1920,1080f/2340,1080f/2400,1536f/2048})
            {
                camera.aspect = aspect;
                for (int level=0; level<3; level++)
                {
                    Assert.That(game.SelectLevel(level), Is.True);
                    yield return null;
                    foreach (var garage in Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None))
                    {
                        var bounds = garage.HitTarget.bounds;
                        var min = camera.WorldToViewportPoint(bounds.min);
                        var max = camera.WorldToViewportPoint(bounds.max);
                        Assert.That(min.x, Is.GreaterThan(0));
                        Assert.That(max.x, Is.LessThan(1));
                        Assert.That(min.y, Is.GreaterThan(0.13f));
                        Assert.That(max.y, Is.LessThan(0.87f));
                    }
                }
            }
            camera.ResetAspect();
        }

        private static void AssertParking(GameplayBootstrapper game)
        {
            foreach (var garage in Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None))
            {
                var state = game.Coordinator.Board.GetGarage(garage.GarageId).Value;
                Assert.That(garage.SlotCount, Is.EqualTo(state.Capacity));
                Assert.That(garage.IsCompleted, Is.EqualTo(state.State == GarageState.Completed));
                var cars = garage.GetComponentsInChildren<CarView>();
                Assert.That(cars.Length, Is.EqualTo(state.Cars.Count));
                System.Array.Sort(cars, (a,b) => b.transform.localPosition.y.CompareTo(a.transform.localPosition.y));
                for (int i=0; i<cars.Length; i++)
                {
                    Assert.That(cars[i].CarId, Is.EqualTo(state.Cars[i].Id));
                    foreach (var layer in cars[i].GetComponentsInChildren<SpriteRenderer>())
                        Assert.That(layer.sprite, Is.Not.Null);
                }
            }
        }

        [UnityTest]
        public IEnumerator GameplaySceneLoadsEveryAuthoredLevelAndTransfersAViewCar()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;

            var gameplay = Object.FindFirstObjectByType<GameplayBootstrapper>();
            Assert.That(gameplay, Is.Not.Null);
            Assert.That(gameplay.CurrentLevel.LevelId, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None).Length, Is.EqualTo(6));
            Assert.That(Object.FindObjectsByType<CarView>(FindObjectsSortMode.None).Length, Is.EqualTo(12));

            for (var levelIndex = 0; levelIndex < 3; levelIndex++)
            {
                Assert.That(gameplay.SelectLevel(levelIndex), Is.True);
                yield return null;
                Assert.That(gameplay.CurrentLevel.LevelId, Is.EqualTo(levelIndex + 1));

                var step = gameplay.CurrentLevel.WinningTransfers[0];
                var expectedCarId = step.ExpectedCarId;
                var carViewBefore = FindCarView(expectedCarId);
                Assert.That(carViewBefore, Is.Not.Null, "The initial visual for the expected car was missing.");

                gameplay.SelectGarage(step.SourceGarageId);
                gameplay.SelectGarage(step.DestinationGarageId);
                Assert.That(gameplay.Coordinator.ActiveTransfer, Is.Not.Null);
                Assert.That(gameplay.Coordinator.ActiveTransfer.Car.Id, Is.EqualTo(expectedCarId));
                if (levelIndex == 0)
                {
                    var positionAtBegin = carViewBefore.transform.position;
                    yield return new WaitForSecondsRealtime(0.12f);
                    Assert.That(gameplay.Coordinator.Board.HasActiveTransfer, Is.True);
                    Assert.That(Vector3.Distance(positionAtBegin, carViewBefore.transform.position), Is.GreaterThan(0.01f),
                        "The car should move along the authored road route instead of teleporting.");
                }
                yield return WaitForTransfer(gameplay);

                AssertParking(gameplay);
                var destination = gameplay.Coordinator.Board.GetGarage(step.DestinationGarageId).Value;
                Assert.That(destination.Cars[destination.Cars.Count - 1].Id, Is.EqualTo(expectedCarId));
                Assert.That(FindCarView(expectedCarId), Is.SameAs(carViewBefore),
                    "Presentation created a replacement instead of preserving the moving car view.");
            }
        }

        [UnityTest]
        public IEnumerator RestartDuringAnimationCancelsAndRestoresExactInitialBoardAndViews()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var gameplay = Object.FindFirstObjectByType<GameplayBootstrapper>();
            var initial = gameplay.Coordinator.Board.InitialSnapshot;
            var step = gameplay.CurrentLevel.WinningTransfers[0];

            gameplay.SelectGarage(step.SourceGarageId);
            gameplay.SelectGarage(step.DestinationGarageId);
            Assert.That(gameplay.Coordinator.Board.HasActiveTransfer, Is.True);
            Assert.That(gameplay.Coordinator.Board.GetReservedCapacity(step.DestinationGarageId).Value, Is.EqualTo(1));

            gameplay.RestartCurrentLevel();
            yield return null;

            Assert.That(gameplay.Coordinator.Board.HasActiveTransfer, Is.False);
            AssertParking(gameplay);
            AssertBoardMatches(initial, gameplay.Coordinator.Board);
            Assert.That(Object.FindObjectsByType<CarView>(FindObjectsSortMode.None).Length, Is.EqualTo(CountCars(initial)));
            Assert.That(FindCarView(step.ExpectedCarId), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator LevelThreeGateBlocksEveryGarageFiveRouteAndUpdatesAfterUnlock()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var gameplay = Object.FindFirstObjectByType<GameplayBootstrapper>();
            Assert.That(gameplay.SelectLevel(2), Is.True);
            yield return null;

            var gate = FindGateView(501);
            Assert.That(gate, Is.Not.Null);
            Assert.That(gate.IsOpen, Is.False);
            var garages = gameplay.Coordinator.Board.GetGarages();
            for (var i = 0; i < garages.Count; i++)
            {
                if (garages[i].GarageId == 5) continue;
                var blocked = gameplay.Coordinator.CanBeginTransfer(5, garages[i].GarageId);
                Assert.That(blocked.IsSuccess, Is.False, "Garage 5 bypassed the closed gate to garage " + garages[i].GarageId);
            }

            var initial = gameplay.Coordinator.Board.GetGarages();
            gameplay.SelectGarage(5);
            gameplay.SelectGarage(105);
            Assert.That(gameplay.Coordinator.Board.HasActiveTransfer, Is.False);
            AssertGarageListsMatch(initial, gameplay.Coordinator.Board.GetGarages());
            gameplay.SelectGarage(5);

            for (var i = 0; i < 4; i++)
            {
                var step = gameplay.CurrentLevel.WinningTransfers[i];
                gameplay.SelectGarage(step.SourceGarageId);
                gameplay.SelectGarage(step.DestinationGarageId);
                Assert.That(gameplay.Coordinator.ActiveTransfer, Is.Not.Null);
                Assert.That(gameplay.Coordinator.ActiveTransfer.Car.Id, Is.EqualTo(step.ExpectedCarId));
                yield return WaitForTransfer(gameplay);
            }

            Assert.That(gameplay.Coordinator.Board.GetGarage(101).Value.State, Is.EqualTo(GarageState.Completed));
            Assert.That(gameplay.Coordinator.Board.IsTrafficGateOpen(501).Value, Is.True);
            Assert.That(gate.IsOpen, Is.True);

            var gatedStep = gameplay.CurrentLevel.WinningTransfers[4];
            Assert.That(gatedStep.SourceGarageId, Is.EqualTo(5));
            Assert.That(gatedStep.DestinationGarageId, Is.EqualTo(105));
            gameplay.SelectGarage(gatedStep.SourceGarageId);
            gameplay.SelectGarage(gatedStep.DestinationGarageId);
            Assert.That(gameplay.Coordinator.ActiveTransfer.Car.Id, Is.EqualTo(gatedStep.ExpectedCarId));
            yield return WaitForTransfer(gameplay);
            Assert.That(gameplay.Coordinator.Board.GetGarage(105).Value.Cars[0].Id, Is.EqualTo(gatedStep.ExpectedCarId));
        }

        [UnityTest]
        public IEnumerator LevelOneWinningSequenceShowsWinStatus()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var gameplay = Object.FindFirstObjectByType<GameplayBootstrapper>();

            for (var i = 0; i < gameplay.CurrentLevel.WinningTransfers.Count; i++)
            {
                var step = gameplay.CurrentLevel.WinningTransfers[i];
                gameplay.SelectGarage(step.SourceGarageId);
                gameplay.SelectGarage(step.DestinationGarageId);
                Assert.That(gameplay.Coordinator.ActiveTransfer, Is.Not.Null);
                Assert.That(gameplay.Coordinator.ActiveTransfer.Car.Id, Is.EqualTo(step.ExpectedCarId));
                yield return WaitForTransfer(gameplay);
            }

            AssertParking(gameplay);
            Assert.That(gameplay.Coordinator.Board.IsWon, Is.True);
            Assert.That(gameplay.StatusMessage, Does.Contain("LEVEL COMPLETE"));
        }

        private static IEnumerator WaitForTransfer(GameplayBootstrapper gameplay)
        {
            var startedAt = Time.realtimeSinceStartup;
            while (gameplay.Coordinator.Board.HasActiveTransfer && Time.realtimeSinceStartup - startedAt < 20f)
                yield return null;
            Assert.That(gameplay.Coordinator.Board.HasActiveTransfer, Is.False,
                "The presentation transfer did not resolve before the test timeout.");
            yield return null;
        }

        private static CarView FindCarView(int carId)
        {
            var views = Object.FindObjectsByType<CarView>(FindObjectsSortMode.None);
            for (var i = 0; i < views.Length; i++)
                if (views[i].CarId == carId) return views[i];
            return null;
        }

        private static TrafficGateView FindGateView(int gateId)
        {
            var views = Object.FindObjectsByType<TrafficGateView>(FindObjectsSortMode.None);
            for (var i = 0; i < views.Length; i++)
                if (views[i].GateId == gateId) return views[i];
            return null;
        }

        private static void AssertBoardMatches(InitialStateSnapshot initial, BoardState board)
        {
            Assert.That(board.HasActiveTransfer, Is.False);
            var actual = board.GetGarages();
            Assert.That(actual.Count, Is.EqualTo(initial.Garages.Count));
            for (var i = 0; i < actual.Count; i++)
            {
                Assert.That(actual[i].GarageId, Is.EqualTo(initial.Garages[i].GarageId));
                Assert.That(actual[i].Capacity, Is.EqualTo(initial.Garages[i].Capacity));
                Assert.That(actual[i].State, Is.EqualTo(initial.Garages[i].State));
                Assert.That(actual[i].AssignedColor, Is.EqualTo(initial.Garages[i].AssignedColor));
                Assert.That(actual[i].Cars.Count, Is.EqualTo(initial.Garages[i].Cars.Count));
                for (var carIndex = 0; carIndex < actual[i].Cars.Count; carIndex++)
                {
                    Assert.That(actual[i].Cars[carIndex].Id, Is.EqualTo(initial.Garages[i].Cars[carIndex].Id));
                    Assert.That(actual[i].Cars[carIndex].Color, Is.EqualTo(initial.Garages[i].Cars[carIndex].Color));
                }
                Assert.That(board.GetReservedCapacity(actual[i].GarageId).Value, Is.Zero);
            }
        }

        private static int CountCars(InitialStateSnapshot initial)
        {
            var count = 0;
            for (var i = 0; i < initial.Garages.Count; i++) count += initial.Garages[i].Cars.Count;
            return count;
        }

        private static void AssertGarageListsMatch(System.Collections.Generic.IReadOnlyList<GarageSnapshot> expected,
            System.Collections.Generic.IReadOnlyList<GarageSnapshot> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (var i = 0; i < expected.Count; i++)
            {
                Assert.That(actual[i].GarageId, Is.EqualTo(expected[i].GarageId));
                Assert.That(actual[i].State, Is.EqualTo(expected[i].State));
                Assert.That(actual[i].AssignedColor, Is.EqualTo(expected[i].AssignedColor));
                Assert.That(actual[i].Cars.Count, Is.EqualTo(expected[i].Cars.Count));
                for (var carIndex = 0; carIndex < expected[i].Cars.Count; carIndex++)
                    Assert.That(actual[i].Cars[carIndex].Id, Is.EqualTo(expected[i].Cars[carIndex].Id));
            }
        }
    }
}
