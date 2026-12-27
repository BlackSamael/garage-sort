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
    public sealed class GameplayPresentationTests
    {
        private static IEnumerator Open()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
        }

        private static GameplayBootstrapper Game => Object.FindFirstObjectByType<GameplayBootstrapper>();
        private static GarageView Garage(int id) => Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None)
            .Single(g => g.GarageId == id);
        private static Vector2 Screen(Vector3 world) => Camera.main.WorldToScreenPoint(world);
        private static void Click(GameplayBootstrapper game, Vector3 world, bool ui = false)
        {
            Physics2D.SyncTransforms();
            game.HandleWorldPress(Screen(world), ui);
        }
        private static string Signature(GameplayBootstrapper game) => string.Join("|", game.Session.GetGarages()
            .Select(g => $"{g.GarageId}/{g.Capacity}/{g.State}/{g.AssignedColor}:" +
                string.Join(",", g.Cars.Select(c => $"{c.Id}/{c.Color}"))));

        [UnityTest]
        public IEnumerator ProductionOriginReadmissionUsesCommittedGarageView()
        {
            yield return Open();
            var game = Game;
            game.SelectLevel(2);
            bool observed = false;
            var returning = new Dictionary<int, int>();
            foreach (var step in game.CurrentLevel.WinningTaps)
            {
                Assert.That(game.Session.TapGarage(step.GarageId).IsSuccess, Is.True);
                for (int i = 0; i < step.TicksAfterTap; i++)
                {
                    Assert.That(game.Session.AdvanceTicks(1).IsSuccess, Is.True);
                    foreach (var car in game.Session.GetTrafficCars())
                        if (car.DestinationGarageId == car.Release.SourceGarageId)
                            returning[car.Release.Car.Id] = car.Release.SourceGarageId;
                    game.RefreshBoard();
                    game.RenderTraffic(1f);
                    foreach (var garage in game.Session.GetGarages())
                        foreach (var car in garage.Cars)
                            if (returning.TryGetValue(car.Id, out int origin) && origin == garage.GarageId)
                            {
                                Assert.That(game.GetCarView(car.Id).GetComponentInParent<GarageView>().GarageId, Is.EqualTo(origin));
                                observed = true;
                                returning.Remove(car.Id);
                            }
                }
            }
            Assert.That(observed, Is.True, "The production replay must exercise origin readmission.");
            Assert.That(game.Session.IsWon, Is.True);
            Assert.That(game.GoalsSatisfied(), Is.True);
        }

        [UnityTest]
        public IEnumerator DynamicallyAssignedColorPermutationDisplaysCompletion()
        {
            yield return Open();
            var game = Game;
            // The same colors can finish in different garages under first-eligible admission.
            var taps = new[] { (2, 15), (1, 23), (1, 29), (1, 29), (3, 12), (3, 17), (1, 11), (1, 13), (3, 12), (3, 35), (3, 27), (3, 38), (3, 26), (3, 22), (3, 28), (3, 30), (3, 26), (3, 26), (3, 42), (3, 21), (3, 31), (3, 28), (3, 30), (3, 20), (3, 34), (3, 19), (3, 41), (3, 20), (3, 25), (3, 24), (3, 30), (3, 28), (3, 29), (3, 41), (3, 30), (3, 24), (3, 22), (3, 46) };
            foreach (var (garageId, ticks) in taps)
            {
                Assert.That(game.Session.TapGarage(garageId).IsSuccess, Is.True);
                Assert.That(game.Session.AdvanceTicks(ticks).IsSuccess, Is.True);
            }
            Assert.That(game.Session.IsWon, Is.True);
            Assert.That(game.CurrentLevel.Goals.Any(g => game.Session.GetGarage(g.GarageId).Value.AssignedColor != g.Color), Is.True);
            Assert.That(game.GoalsSatisfied(), Is.True);
        }

        [UnityTest]
        public IEnumerator EachProductionLevelHasOneStableViewPerCar()
        {
            yield return Open();
            var game = Game;
            for (int level = 0; level < 3; level++)
            {
                Assert.That(game.SelectLevel(level), Is.True);
                yield return null;
                Assert.That(game.Session, Is.Not.Null);
                var ids = game.Session.GetGarages().SelectMany(g => g.Cars).Select(c => c.Id).ToArray();
                Assert.That(ids.Length, Is.EqualTo(game.CurrentLevel.CarCount));
                Assert.That(Object.FindObjectsByType<CarView>(FindObjectsSortMode.None).Length, Is.EqualTo(ids.Length));
                var garageViews = Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None);
                Assert.That(garageViews.Select(g => g.GarageId), Is.EquivalentTo(
                    game.CurrentLevel.Garages.Select(g => g.GarageId)));
                foreach (int id in ids) Assert.That(game.GetCarView(id).CarId, Is.EqualTo(id));
                foreach (var garage in game.Session.GetGarages())
                {
                    Assert.That(Garage(garage.GarageId).SlotCount, Is.EqualTo(garage.Capacity));
                    Assert.That(Garage(garage.GarageId).IsCompleted, Is.EqualTo(garage.State == GarageState.Completed));
                }
            }
        }

        [UnityTest]
        public IEnumerator ParkedCarAndGarageHitsReleaseTheSameBatchAndUiIsIgnored()
        {
            yield return Open();
            var game = Game;
            var original = Signature(game);
            var garage = game.Session.GetGarages().First(g => g.Cars.Count > 1 && g.State != GarageState.Completed);
            var expected = garage.Cars.TakeWhile(c => c.Color == garage.Cars[0].Color).Select(c => c.Id).ToArray();
            var firstView = game.GetCarView(garage.Cars[0].Id);
            Click(game, game.GetCarView(garage.Cars[garage.Cars.Count - 1].Id).transform.position, true);
            Assert.That(Signature(game), Is.EqualTo(original));
            Click(game, game.GetCarView(garage.Cars[garage.Cars.Count - 1].Id).transform.position);
            Assert.That(game.Session.GetTrafficCars().Select(c => c.Release.Car.Id), Is.EquivalentTo(expected));
            Assert.That(game.GetCarView(firstView.CarId), Is.SameAs(firstView));
            var afterCar = Signature(game);
            game.RestartCurrentLevel();
            Click(game, Garage(garage.GarageId).transform.position);
            Assert.That(Signature(game), Is.EqualTo(afterCar));
            Assert.That(game.Session.GetTrafficCars().Select(c => c.Release.Car.Id), Is.EquivalentTo(expected));
        }

        [UnityTest]
        public IEnumerator TrafficMovesWithoutChangingIdentityAndRestartClearsIt()
        {
            yield return Open();
            var game = Game;
            string initial = Signature(game);
            var garage = game.Session.GetGarages().First(g => g.Cars.Count >= 2 && g.State != GarageState.Completed
                && g.Cars[0].Color == g.Cars[1].Color);
            var view = game.GetCarView(garage.Cars[0].Id);
            game.SelectGarage(garage.GarageId);
            Assert.That(game.Session.GetTrafficCars().Count, Is.GreaterThanOrEqualTo(2));
            yield return new WaitForSecondsRealtime(0.55f);
            var traffic = game.Session.GetTrafficCars();
            Assert.That(traffic.Any(c => c.SegmentId.HasValue), Is.True);
            Assert.That(game.GetCarView(view.CarId), Is.SameAs(view));
            long tick = game.Session.TrafficTick;
            game.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(game.Session.TrafficTick, Is.EqualTo(tick));
            game.RestartCurrentLevel();
            Assert.That(game.Session.TrafficTick, Is.Zero);
            Assert.That(game.Session.GetTrafficCars(), Is.Empty);
            Assert.That(Signature(game), Is.EqualTo(initial));
            Assert.That(game.GetCarView(view.CarId), Is.SameAs(view));
        }

        [UnityTest]
        public IEnumerator RoadHitsAndCompletedGaragesDoNotRelease()
        {
            yield return Open();
            var game = Game;
            var garage = game.Session.GetGarages().First(g => g.Cars.Count > 0 && g.State != GarageState.Completed);
            game.SelectGarage(garage.GarageId);
            yield return new WaitForSecondsRealtime(0.4f);
            game.SetPaused(true);
            var roadCar = game.Session.GetTrafficCars().FirstOrDefault(c => c.SegmentId.HasValue);
            Assert.That(roadCar, Is.Not.Null);
            game.SetPaused(false);
            var before = Signature(game);
            int count = game.Session.GetTrafficCars().Count;
            Click(game, game.GetCarView(roadCar.Release.Car.Id).transform.position);
            Assert.That(Signature(game), Is.EqualTo(before));
            Assert.That(game.Session.GetTrafficCars().Count, Is.EqualTo(count));
            game.SelectLevel(2);
            var completed = game.Session.GetGarages().FirstOrDefault(g => g.State == GarageState.Completed);
            if (completed != null)
            {
                before = Signature(game);
                Click(game, Garage(completed.GarageId).transform.position);
                Assert.That(Signature(game), Is.EqualTo(before));
            }
        }

        [UnityTest]
        public IEnumerator GateAndAdmissionViewsFollowSessionAndLevelSwitchDisposesViews()
        {
            yield return Open();
            var game = Game;
            var old = game.GetCarView(game.Session.GetGarages()[0].Cars[0].Id);
            game.SelectLevel(2);
            yield return null;
            Assert.That(old == null, Is.True);
            var gate = Object.FindFirstObjectByType<TrafficGateView>();
            Assert.That(gate.IsOpen, Is.False);
            game.SelectGarage(5);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(game.Session.GetTrafficCars().Any(c => c.State == TrafficState.WaitingAtTrafficGate), Is.True);
            Assert.That(gate.IsOpen, Is.False);
            game.RestartCurrentLevel();
            Assert.That(game.Session.GetTrafficCars(), Is.Empty);
            Assert.That(gate.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator SnapshotPosesTrackRoadWaitingAndCommittedAdmission()
        {
            yield return Open();
            var game = Game;
            game.SelectLevel(2);
            yield return null;
            var garages = Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None).ToDictionary(g => g.GarageId);
            var roads = Object.FindObjectsByType<RoadSegmentView>(FindObjectsSortMode.None).ToDictionary(r => r.SegmentId);
            var mapper = new TrafficVisualMapper(game.CurrentLevel, garages, roads);
            var lengths = game.CurrentLevel.Traffic.Segments.ToDictionary(s => s.SegmentId, s => s.Length);
            bool sawRoad = false, sawGate = false, sawEntry = false, sawCommit = false, sawMultiple = false;
            var enteringIds = new HashSet<int>();
            Assert.That(game.Session.TapGarage(5).IsSuccess, Is.True);
            for (int tick = 0; tick < 12; tick++)
            {
                Assert.That(game.Session.AdvanceTicks(1).IsSuccess, Is.True);
                var traffic = game.Session.GetTrafficCars();
                var poses = mapper.Capture(game.Session.GetGarages(), traffic);
                foreach (var car in traffic)
                    if (car.State == TrafficState.WaitingAtTrafficGate)
                    {
                        sawGate = true;
                        Assert.That(float.IsNaN(poses[car.Release.Car.Id].Position.x), Is.False);
                    }
            }
            game.RestartCurrentLevel();
            foreach (var step in game.CurrentLevel.WinningTaps)
            {
                Assert.That(game.Session.TapGarage(step.GarageId).IsSuccess, Is.True);
                for (int tick = 0; tick < step.TicksAfterTap; tick++)
                {
                    Assert.That(game.Session.AdvanceTicks(1).IsSuccess, Is.True);
                    var traffic = game.Session.GetTrafficCars();
                    var poses = mapper.Capture(game.Session.GetGarages(), traffic);
                    sawMultiple |= traffic.Count > 1;
                    foreach (var car in traffic)
                    {
                        var pose = poses[car.Release.Car.Id];
                        Assert.That(pose.Parent, Is.Null);
                        if (car.SegmentId.HasValue)
                        {
                            sawRoad = true;
                            var road = roads[car.SegmentId.Value];
                            var expected = Vector2.Lerp(road.VisualStart, road.VisualEnd,
                                (float)car.Progress / lengths[car.SegmentId.Value]);
                            Assert.That(Vector2.Distance(pose.Position, expected), Is.LessThan(0.001f));
                        }
                        if (car.State == TrafficState.WaitingAtTrafficGate)
                        {
                            sawGate = true;
                            Assert.That(car.GateId.HasValue, Is.True);
                            Assert.That(float.IsNaN(pose.Position.x), Is.False);
                        }
                        if (car.DestinationGarageId.HasValue)
                        {
                            sawEntry = true;
                            enteringIds.Add(car.Release.Car.Id);
                        }
                    }
                    foreach (var garage in game.Session.GetGarages())
                        foreach (var car in garage.Cars)
                            if (enteringIds.Remove(car.Id))
                            {
                                sawCommit = true;
                                Assert.That(poses[car.Id].Parent, Is.SameAs(garages[garage.GarageId]));
                            }
                }
            }
            Assert.That(sawRoad && sawGate && sawEntry && sawCommit && sawMultiple, Is.True,
                $"road={sawRoad} gate={sawGate} entry={sawEntry} commit={sawCommit} multiple={sawMultiple}");
            Assert.That(game.Session.IsWon, Is.True);
            game.RestartCurrentLevel();
        }

        [UnityTest]
        public IEnumerator WaitingPosesUseDomainRanksRegardlessOfSnapshotEnumeration()
        {
            yield return Open();
            var game = Game;
            game.SelectLevel(2);
            yield return null;
            var garages = Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None).ToDictionary(g => g.GarageId);
            var roads = Object.FindObjectsByType<RoadSegmentView>(FindObjectsSortMode.None).ToDictionary(r => r.SegmentId);
            var mapper = new TrafficVisualMapper(game.CurrentLevel, garages, roads);
            var lengths = game.CurrentLevel.Traffic.Segments.ToDictionary(s => s.SegmentId, s => s.Length);
            int headway = game.CurrentLevel.Traffic.Headway;
            game.Session.TapGarage(5);
            bool sawGate = false, sawEntry = false;
            void CheckPoses()
            {
                var traffic = game.Session.GetTrafficCars();
                var snapshots = game.Session.GetGarages();
                var poses = mapper.Capture(snapshots, traffic);
                var reversed = mapper.Capture(snapshots, traffic.Reverse().ToArray());
                foreach (var car in traffic.Where(c => c.WaitingQueueRank.HasValue))
                {
                    int rank = car.WaitingQueueRank.Value;
                    var pose = poses[car.Release.Car.Id];
                    Assert.That(Vector2.Distance(pose.Position, reversed[car.Release.Car.Id].Position), Is.LessThan(0.001f));
                    Assert.That(Vector2.Distance(pose.Position, mapper.Capture(snapshots, traffic)[car.Release.Car.Id].Position),
                        Is.LessThan(0.001f));
                    if (car.State == TrafficState.WaitingAtTrafficGate)
                    {
                        sawGate = true;
                        var segments = car.Itinerary.SegmentIds;
                        int previous = segments[(car.RouteIndex + segments.Count - 1) % segments.Count];
                        var road = roads[previous];
                        var expected = Vector2.Lerp(road.VisualEnd, road.VisualStart,
                            Mathf.Clamp01((rank + 1) * headway / (float)lengths[previous]));
                        Assert.That(Vector2.Distance(pose.Position, expected), Is.LessThan(0.001f));
                    }
                    if (car.DestinationGarageId.HasValue)
                    {
                        sawEntry = true;
                        var target = garages[car.DestinationGarageId.Value];
                        var snapshot = snapshots.Single(g => g.GarageId == car.DestinationGarageId);
                        int slot = Mathf.Min(snapshot.Cars.Count + rank, target.SlotCount - 1);
                        Vector2 waiting = target.ExitPoint + (Vector2)target.transform.up * (0.65f + rank * 0.8f);
                        Vector2 expected = car.State == TrafficState.EnteringGarage
                            ? Vector2.Lerp(waiting, target.SlotPosition(slot), 0.65f) : waiting;
                        Assert.That(Vector2.Distance(pose.Position, expected), Is.LessThan(0.001f));
                    }
                }
            }
            for (int i = 0; i < 12; i++)
            {
                game.Session.AdvanceTicks(1);
                CheckPoses();
            }
            game.RestartCurrentLevel();
            foreach (var step in game.CurrentLevel.WinningTaps)
            {
                Assert.That(game.Session.TapGarage(step.GarageId).IsSuccess, Is.True);
                for (int i = 0; i < step.TicksAfterTap; i++)
                {
                    game.Session.AdvanceTicks(1);
                    CheckPoses();
                }
            }
            Assert.That(sawGate && sawEntry, Is.True);
            game.RestartCurrentLevel();
        }

        [UnityTest]
        public IEnumerator BlockedJunctionRendersAtTheEndOfItsActualLane()
        {
            yield return Open();
            var game = Game;
            var level = game.CurrentLevel;
            var source = level.Circulation.First(c => game.Session.GetGarage(c.SourceGarageId).Value.Cars.Count > 0);
            int first = source.SegmentIds[0], blocked = source.SegmentIds[1];
            var graph = RoadGraph.Create(level.RoadNodes.Select(n => new RoadNode(n.Id)),
                level.RoadSegments.Select(r => new RoadSegment(r.Id, r.FromNodeId, r.ToNodeId, r.Id == blocked))).Value;
            var network = RoadNetwork.Create(graph, level.GarageConnections.Select(c =>
                new GarageRoadConnection(c.GarageId, c.EntryNodeIds, c.ExitNodeIds)),
                new FixedRoute[0], new TrafficGateConfiguration[0]).Value;
            var configs = game.Session.GetGarages().Select(g => new GarageConfiguration(g.GarageId,
                g.Capacity, g.State, g.AssignedColor, g.Cars, g.ReleaseStagingCapacity));
            var settings = new TrafficConfiguration(level.Traffic.Segments.Select(s =>
                new TrafficSegmentSettings(s.SegmentId, s.Length, 1, 0)), 2, 1, 1, 1, 1, 1, 4);
            var loops = level.Circulation.Select(c => new CirculationItinerary(c.SourceGarageId,
                c.SegmentIds, new GarageEncounter[0]));
            var board = BoardState.CreateWithTraffic(configs, network, settings, loops).Value;
            Assert.That(board.ReleaseBatch(source.SourceGarageId).IsSuccess, Is.True);
            for (int i = 0; i < 20; i++) Assert.That(board.AdvanceTrafficTick().IsSuccess, Is.True);
            var waiting = board.GetTrafficCars().First(c => c.State == TrafficState.WaitingAtJunction);
            Assert.That(waiting.SegmentId, Is.EqualTo(first));
            var garages = Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None).ToDictionary(g => g.GarageId);
            var roads = Object.FindObjectsByType<RoadSegmentView>(FindObjectsSortMode.None).ToDictionary(r => r.SegmentId);
            var mapper = new TrafficVisualMapper(level, garages, roads);
            var pose = mapper.Capture(board.GetGarages(), board.GetTrafficCars())[waiting.Release.Car.Id];
            int length = level.Traffic.Segments.Single(s => s.SegmentId == first).Length;
            var expected = Vector2.Lerp(roads[first].VisualStart, roads[first].VisualEnd, (float)waiting.Progress / length);
            Assert.That(Vector2.Distance(pose.Position, expected), Is.LessThan(0.001f));
            Assert.That(pose.Parent, Is.Null);
        }

        [UnityTest]
        public IEnumerator CompletionRequiresSessionWinAndAuthoredGoals()
        {
            yield return Open();
            var game = Game;
            Assert.That(game.IsCompletionDisplayed, Is.False);
            foreach (var step in game.CurrentLevel.WinningTaps)
            {
                Assert.That(game.Session.TapGarage(step.GarageId).IsSuccess, Is.True);
                Assert.That(game.Session.AdvanceTicks(step.TicksAfterTap).IsSuccess, Is.True);
            }
            Assert.That(game.Session.IsWon, Is.True);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(game.GoalsSatisfied(), Is.True);
            Assert.That(game.IsCompletionDisplayed, Is.True);
            foreach (var goal in game.CurrentLevel.Goals)
            {
                var garage = game.Session.GetGarage(goal.GarageId).Value;
                Assert.That(garage.AssignedColor, Is.EqualTo(goal.Color));
                Assert.That(Garage(goal.GarageId).IsCompleted, Is.True);
                Assert.That(Garage(goal.GarageId).GetComponentsInChildren<CarView>().Length, Is.EqualTo(goal.Capacity));
            }
            game.RestartCurrentLevel();
            Assert.That(game.IsCompletionDisplayed, Is.False);
        }
    }
}
