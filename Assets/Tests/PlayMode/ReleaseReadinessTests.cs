using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GarageSort.Domain;
using GarageSort.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GarageSort.Presentation.Tests
{
    public sealed class ReleaseReadinessTests
    {
        private static IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("GarageSortGameplay");
            yield return null;
        }

        private static string Board(GameplayBootstrapper game) => string.Join("|", game.Session.GetGarages()
            .Select(g => $"{g.GarageId}/{g.Capacity}/{g.ReleaseStagingCapacity}/{g.State}/{g.AssignedColor}:" +
                string.Join(",", g.Cars.Select(c => $"{c.Id}/{c.Color}"))));

        private static void Tap(GameplayBootstrapper game, int id)
        {
            var garage = Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None).Single(g => g.GarageId == id);
            Physics2D.SyncTransforms();
            game.HandleWorldPress(Camera.main.WorldToScreenPoint(garage.transform.position), false);
        }

        private static void Sync(GameplayBootstrapper game)
        {
            game.RefreshBoard();
            game.RenderTraffic(1f);
        }

        private static void CheckOwnership(GameplayBootstrapper game, Dictionary<int, CarView> views,
            Dictionary<int, CarColor> colors)
        {
            var garages = game.Session.GetGarages();
            var traffic = game.Session.GetTrafficCars();
            var cars = garages.SelectMany(g => g.Cars).Concat(traffic.Select(c => c.Release.Car)).ToArray();
            Assert.That(cars.Select(c => c.Id).Distinct().Count(), Is.EqualTo(colors.Count));
            Assert.That(cars.Length, Is.EqualTo(colors.Count));
            foreach (var car in cars)
            {
                Assert.That(car.Color, Is.EqualTo(colors[car.Id]));
                Assert.That(game.GetCarView(car.Id), Is.SameAs(views[car.Id]));
            }
            var garageViews = Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None).ToDictionary(g => g.GarageId);
            foreach (var garage in garages)
            {
                Assert.That(garage.Cars.Count, Is.LessThanOrEqualTo(garage.Capacity));
                if (garage.State == GarageState.Filling)
                    Assert.That(garage.Cars.All(c => c.Color == garage.AssignedColor), Is.True);
                if (garage.State == GarageState.Completed)
                    Assert.That(garage.Cars.Count, Is.EqualTo(garage.Capacity));
                foreach (var car in garage.Cars)
                    Assert.That(game.GetCarView(car.Id).transform.parent, Is.EqualTo(
                        garageViews[garage.GarageId].transform));
            }
            foreach (var car in traffic)
                Assert.That(game.GetCarView(car.Release.Car.Id).GetComponentInParent<GarageView>(), Is.Null);
            foreach (var lane in traffic.Where(c => c.SegmentId.HasValue).GroupBy(c => c.SegmentId))
            {
                var positions = lane.Select(c => c.Progress).OrderBy(p => p).ToArray();
                for (int i = 1; i < positions.Length; i++)
                    Assert.That(positions[i] - positions[i - 1], Is.GreaterThanOrEqualTo(game.CurrentLevel.Traffic.Headway));
            }
        }

        [UnityTest]
        public IEnumerator ProductionSolutionsRunThroughSceneAndRestoreAcrossRepeatedSwitches()
        {
            yield return Open();
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            for (int level = 0; level < 3; level++)
            {
                Assert.That(game.SelectLevel(level), Is.True);
                string initial = Board(game);
                var colors = game.Session.GetGarages().SelectMany(g => g.Cars).ToDictionary(c => c.Id, c => c.Color);
                var views = colors.Keys.ToDictionary(id => id, id => game.GetCarView(id));
                Assert.That(colors.Count, Is.EqualTo(game.CurrentLevel.CarCount));
                foreach (var authored in game.CurrentLevel.Garages)
                    Assert.That(game.Session.GetGarage(authored.GarageId).Value.Cars.Select(c => (c.Id, c.Color)),
                        Is.EqualTo(authored.InitialCars.Select(c => (c.Id, c.Color))));
                foreach (var step in game.CurrentLevel.WinningTaps)
                {
                    var before = game.Session.GetGarage(step.GarageId).Value;
                    var expected = before.Cars.TakeWhile(c => c.Color == before.Cars[0].Color).Select(c => c.Id).ToArray();
                    Tap(game, step.GarageId);
                    Assert.That(game.Session.GetTrafficCars().Where(c => c.Release.SourceGarageId == step.GarageId &&
                        c.State == TrafficState.ReleaseStaged).Select(c => c.Release.Car.Id), Does.Contain(expected[0]));
                    for (int i = 0; i < step.TicksAfterTap; i++)
                    {
                        Assert.That(game.Session.AdvanceTicks(1).IsSuccess, Is.True);
                        if (i % 10 == 0 || i == step.TicksAfterTap - 1)
                        {
                            Sync(game);
                            CheckOwnership(game, views, colors);
                        }
                    }
                }
                Assert.That(game.Session.IsWon, Is.True);
                Assert.That(game.IsCompletionDisplayed, Is.True);
                Assert.That(game.GoalsSatisfied(), Is.True);
                game.RestartCurrentLevel();
                Assert.That(Board(game), Is.EqualTo(initial));
                Assert.That(game.Session.GetTrafficCars(), Is.Empty);
                foreach (var id in colors.Keys) Assert.That(game.GetCarView(id), Is.SameAs(views[id]));
            }
            for (int i = 0; i < 18; i++)
            {
                int level = i % 3;
                Assert.That(game.SelectLevel(level), Is.True);
                yield return null;
                Assert.That(Object.FindObjectsByType<CarView>(FindObjectsSortMode.None).Length,
                    Is.EqualTo(game.CurrentLevel.CarCount));
                Assert.That(game.Session.GetTrafficCars(), Is.Empty);
            }
        }

        [UnityTest]
        public IEnumerator LevelThreeGateUnlocksThroughSceneAndRestartsClosed()
        {
            yield return Open();
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            Assert.That(game.SelectLevel(2), Is.True);
            var gate = Object.FindFirstObjectByType<TrafficGateView>();
            string initial = Board(game);
            var colors = game.Session.GetGarages().SelectMany(g => g.Cars).ToDictionary(c => c.Id, c => c.Color);
            var views = colors.Keys.ToDictionary(id => id, id => game.GetCarView(id));
            var batch = game.Session.GetGarage(5).Value.Cars.TakeWhile(c =>
                c.Color == game.Session.GetGarage(5).Value.Cars[0].Color).Select(c => c.Id).ToArray();
            Tap(game, 5);
            void Advance(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    Assert.That(game.Session.AdvanceTicks(1).IsSuccess, Is.True);
                    Sync(game);
                    CheckOwnership(game, views, colors);
                }
            }
            Advance(5);
            Assert.That(gate.IsOpen, Is.False);
            Assert.That(game.Session.GetTrafficCars().Where(c => c.GateId == 501)
                .OrderBy(c => c.WaitingQueueRank).Select(c => c.Release.Car.Id), Is.EqualTo(batch));
            game.RestartCurrentLevel();
            batch = null;
            var crossed = new List<int>();
            foreach (var step in game.CurrentLevel.WinningTaps)
            {
                if (step.GarageId == 5 && batch == null)
                    batch = game.Session.GetGarage(5).Value.Cars.TakeWhile(c =>
                        c.Color == game.Session.GetGarage(5).Value.Cars[0].Color).Select(c => c.Id).ToArray();
                Tap(game, step.GarageId);
                for (int i = 0; i < step.TicksAfterTap; i++)
                {
                    Advance(1);
                    if (batch == null) continue;
                    foreach (var car in game.Session.GetTrafficCars().Where(c => c.SegmentId == 313))
                    {
                        if (!batch.Contains(car.Release.Car.Id) || crossed.Contains(car.Release.Car.Id)) continue;
                        Assert.That(gate.IsOpen, Is.True);
                        crossed.Add(car.Release.Car.Id);
                    }
                }
            }
            Assert.That(game.Session.GetGarage(101).Value.State, Is.EqualTo(GarageState.Completed));
            Assert.That(gate.IsOpen, Is.True);
            Assert.That(game.Session.IsWon, Is.True);
            Assert.That(crossed, Is.EqualTo(batch));
            game.RestartCurrentLevel();
            Assert.That(gate.IsOpen, Is.False);
            Assert.That(Board(game), Is.EqualTo(initial));
            Assert.That(game.Session.GetTrafficCars(), Is.Empty);
            Assert.That(game.CurrentLevel.Garages.All(g => game.Session.GetReservationCount(g.GarageId) == 0), Is.True);
        }

        [UnityTest]
        public IEnumerator RestartAndInputAreSafeDuringTrafficAndPause()
        {
            yield return Open();
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            game.SelectLevel(2);
            string initial = Board(game);
            Tap(game, 5);
            var after = Board(game);
            game.SetPaused(true);
            Tap(game, 1);
            Assert.That(Board(game), Is.EqualTo(after));
            game.SetPaused(false);
            for (int i = 0; i < 5; i++) Tap(game, 5);
            for (int i = 0; i < 6; i++) { game.Session.AdvanceTicks(1); Sync(game); }
            Assert.That(game.Session.GetTrafficCars().Any(c => c.State == TrafficState.WaitingAtTrafficGate), Is.True);
            game.RestartCurrentLevel();
            Assert.That(Board(game), Is.EqualTo(initial));
            Assert.That(game.Session.GetTrafficCars(), Is.Empty);
            Assert.That(game.Session.TrafficTick, Is.Zero);
            Assert.That(game.IsCompletionDisplayed, Is.False);
        }
    }
}
