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
        public System.Collections.IEnumerator ThemeAndParkingViewsMatchAuthoredQueues()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            var colors = new System.Collections.Generic.HashSet<Color>();
            foreach (CarColor color in System.Enum.GetValues(typeof(CarColor)))
                Assert.That(colors.Add(game.Theme.For(color)), Is.True);
            AssertParking(game);
        }

        [UnityTest]
        public System.Collections.IEnumerator GarageActivationInvokesOneAtomicBatchReleaseWithoutDestination()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            var garage = game.ReleaseService.Board.GetGarages()[0];
            var exitColor = garage.Cars[0].Color;
            var expected = 0;
            while (expected < garage.Cars.Count && garage.Cars[expected].Color == exitColor) expected++;
            Assert.That(expected, Is.GreaterThan(0));

            game.SelectGarage(garage.GarageId);

            Assert.That(game.ReleaseService.Board.GetStagedCarCount(garage.GarageId).Value, Is.EqualTo(expected));
            Assert.That(game.ReleaseService.Board.GetGarage(garage.GarageId).Value.Cars.Count,
                Is.EqualTo(garage.Cars.Count - expected));
            Assert.That(game.StatusMessage, Does.Contain("Released " + expected + " car"));
            AssertParking(game);
        }

        [UnityTest]
        public System.Collections.IEnumerator LevelThreeGarageFiveBatchReleaseDoesNotBypassOrOpenGate()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            Assert.That(game.SelectLevel(2), Is.True);
            yield return null;
            var board = game.ReleaseService.Board;
            var gate = game.CurrentLevel.TrafficGates[0];
            Assert.That(board.IsTrafficGateOpen(gate.GateId).Value, Is.False);
            foreach (var route in game.CurrentLevel.Routes)
                if (route.SourceGarageId == 5)
                    Assert.That(route.OrderedSegmentIds, Does.Contain(gate.SegmentId));

            game.SelectGarage(5);

            Assert.That(board.IsTrafficGateOpen(gate.GateId).Value, Is.False);
            Assert.That(board.GetStagedCarCount(5).Value, Is.EqualTo(2));
            Assert.That(board.GetGarage(5).Value.Cars.Count, Is.EqualTo(2));
        }

        [UnityTest]
        public System.Collections.IEnumerator RestartRestoresExactInitialBoardAndViewsAfterBatchRelease()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            var initial = game.ReleaseService.Board.InitialSnapshot;
            var firstGarageId = initial.Garages[0].GarageId;
            game.SelectGarage(firstGarageId);
            Assert.That(game.ReleaseService.Board.HasStagedCars, Is.True);

            game.RestartCurrentLevel();
            yield return null;

            Assert.That(game.ReleaseService.Board.GetStagedCars().Count, Is.Zero);
            AssertBoardMatches(initial, game.ReleaseService.Board);
            AssertParking(game);
        }

        private static void AssertParking(GameplayBootstrapper game)
        {
            foreach (var garage in Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None))
            {
                var snapshot = game.ReleaseService.Board.GetGarage(garage.GarageId).Value;
                Assert.That(garage.SlotCount, Is.EqualTo(snapshot.Capacity));
                Assert.That(garage.IsCompleted, Is.EqualTo(snapshot.State == GarageState.Completed));
                var cars = garage.GetComponentsInChildren<CarView>();
                Assert.That(cars.Length, Is.EqualTo(snapshot.Cars.Count));
            }
        }

        private static void AssertBoardMatches(InitialStateSnapshot initial, BoardState board)
        {
            var actual = board.GetGarages();
            Assert.That(actual.Count, Is.EqualTo(initial.Garages.Count));
            for (var i = 0; i < actual.Count; i++)
            {
                Assert.That(actual[i].GarageId, Is.EqualTo(initial.Garages[i].GarageId));
                Assert.That(actual[i].Capacity, Is.EqualTo(initial.Garages[i].Capacity));
                Assert.That(actual[i].ReleaseStagingCapacity, Is.EqualTo(initial.Garages[i].ReleaseStagingCapacity));
                Assert.That(actual[i].State, Is.EqualTo(initial.Garages[i].State));
                Assert.That(actual[i].AssignedColor, Is.EqualTo(initial.Garages[i].AssignedColor));
                Assert.That(actual[i].Cars.Count, Is.EqualTo(initial.Garages[i].Cars.Count));
                for (var carIndex = 0; carIndex < actual[i].Cars.Count; carIndex++)
                    Assert.That(actual[i].Cars[carIndex].Id, Is.EqualTo(initial.Garages[i].Cars[carIndex].Id));
            }
        }
    }
}
