using System.Collections.Generic;
using System.Linq;
using GarageSort.Application;
using GarageSort.Data;
using GarageSort.Domain;
using NUnit.Framework;
using UnityEditor;

namespace GarageSort.Domain.Tests
{
    public sealed class GameplaySessionTests
    {
        private static LevelDefinition Load(int level)
        {
            string[] names = { "Level01_FirstParking", "Level02_ExpandedRouting", "Level03_TrafficControl" };
            var asset = AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                "Assets/GameContent/Levels/" + names[level - 1] + ".asset");
            Assert.That(asset, Is.Not.Null);
            return asset;
        }

        private static GameplaySession Create(IGameplayLevel level)
        {
            var result = GameplaySession.Create(level);
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.Message);
            return result.Value;
        }

        private static string Signature(GameplaySession session)
        {
            return session.TrafficTick + "|" + string.Join("|", session.GetGarages().Select(g =>
                $"{g.GarageId}:{g.Capacity}:{g.State}:{g.AssignedColor}:" +
                string.Join(",", g.Cars.Select(c => $"{c.Id}/{c.Color}")))) + "|" +
                string.Join("|", session.GetTrafficCars().Select(c =>
                    $"{c.Release.Car.Id}:{c.Release.BatchId}:{c.Release.ReleaseSequence}:{c.State}:" +
                    $"{c.SegmentId}:{c.Progress}:{c.RouteIndex}:{c.Lap}:{c.GateId}:{c.DestinationGarageId}"));
        }

        private static void AssertOwnership(GameplaySession session, int[] initialIds)
        {
            var ids = session.GetGarages().SelectMany(g => g.Cars).Select(c => c.Id)
                .Concat(session.GetTrafficCars().Select(c => c.Release.Car.Id)).OrderBy(id => id);
            Assert.That(ids, Is.EqualTo(initialIds));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ProductionSessionStartsFromAuthoredState(int levelNumber)
        {
            var level = Load(levelNumber);
            var first = Create(level);
            var second = Create(level);
            Assert.That(first.TrafficTick, Is.Zero);
            Assert.That(first.GetTrafficCars(), Is.Empty);
            Assert.That(first.GetGarages().Count, Is.EqualTo(level.GarageCount));
            foreach (var authored in level.Garages)
            {
                var runtime = first.GetGarage(authored.GarageId).Value;
                Assert.That(runtime.Capacity, Is.EqualTo(authored.Capacity));
                Assert.That(runtime.ReleaseStagingCapacity, Is.EqualTo(authored.ReleaseStagingCapacity));
                Assert.That(runtime.State, Is.EqualTo(authored.InitialState));
                Assert.That(runtime.AssignedColor, Is.EqualTo(authored.AssignedColor));
                Assert.That(runtime.Cars.Select(c => (c.Id, c.Color)),
                    Is.EqualTo(authored.InitialCars.Select(c => (c.Id, c.Color))));
            }
            string original = Signature(second);
            Assert.That(first.TapGarage(level.WinningTaps[0].GarageId).IsSuccess, Is.True);
            Assert.That(Signature(second), Is.EqualTo(original));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ProductionWinningSequenceReplaysAndRestartsExactly(int levelNumber)
        {
            var level = Load(levelNumber);
            var session = Create(level);
            var original = Signature(session);
            var initialIds = session.GetGarages().SelectMany(g => g.Cars).Select(c => c.Id).OrderBy(id => id).ToArray();
            var trace = new List<string>();
            for (int run = 0; run < 2; run++)
            {
                int stepIndex = 0;
                foreach (var step in level.WinningTaps)
                {
                    var garage = session.GetGarage(step.GarageId).Value;
                    Assert.That(garage.Cars.Count, Is.GreaterThan(0), $"Step {stepIndex}");
                    var expected = garage.Cars.TakeWhile(c => c.Color == garage.Cars[0].Color).Select(c => c.Id).ToArray();
                    var release = session.TapGarage(step.GarageId);
                    Assert.That(release.IsSuccess, Is.True, release.IsSuccess ? "" : release.Error.Message);
                    Assert.That(release.Value.Cars.Select(c => c.Car.Id), Is.EqualTo(expected));
                    for (int tick = 0; tick < step.TicksAfterTap; tick++)
                    {
                        Assert.That(session.AdvanceTicks(1).IsSuccess, Is.True);
                        AssertOwnership(session, initialIds);
                    }
                    string signature = Signature(session);
                    if (run == 0) trace.Add(signature);
                    else Assert.That(signature, Is.EqualTo(trace[stepIndex]));
                    stepIndex++;
                }
                Assert.That(session.IsWon, Is.True);
                Assert.That(session.GetTrafficCars(), Is.Empty);
                foreach (var garage in session.GetGarages())
                {
                    Assert.That(session.GetReservationCount(garage.GarageId), Is.Zero);
                    var goal = level.Goals.SingleOrDefault(g => g.GarageId == garage.GarageId);
                    if (goal != null)
                    {
                        Assert.That(garage.State, Is.EqualTo(GarageState.Completed));
                        Assert.That(garage.AssignedColor, Is.EqualTo(goal.Color));
                    }
                }
                session.Restart();
                Assert.That(Signature(session), Is.EqualTo(original));
            }
        }

        [Test]
        public void ParkedCarsResolveToTheSameGarageBatchAndInvalidCommandsLeaveStateUnchanged()
        {
            var level = Load(1);
            var a = Create(level);
            var b = Create(level);
            int firstCar = a.GetGarage(1).Value.Cars[0].Id;
            int otherCar = b.GetGarage(1).Value.Cars[3].Id;
            // A future input adapter resolves a parked car to its containing garage.
            int Resolve(GameplaySession session, int carId) => session.GetGarages()
                .Single(g => g.Cars.Any(c => c.Id == carId)).GarageId;
            var first = a.TapGarage(Resolve(a, firstCar)).Value;
            var other = b.TapGarage(Resolve(b, otherCar)).Value;
            Assert.That(first.Cars.Select(c => c.Car.Id), Is.EqualTo(other.Cars.Select(c => c.Car.Id)));
            Assert.That(Signature(a), Is.EqualTo(Signature(b)));
            string before = Signature(a);
            Assert.That(a.TapGarage(-1).IsSuccess, Is.False);
            Assert.That(a.AdvanceTicks(-1).IsSuccess, Is.False);
            Assert.That(Signature(a), Is.EqualTo(before));
        }

        [Test]
        public void CapacityBlockedBatchDoesNotMutateSession()
        {
            var session = Create(new SmallStagingLevel());
            string before = Signature(session);
            var result = session.TapGarage(1);
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(DomainErrorCode.InsufficientStagingCapacity));
            Assert.That(Signature(session), Is.EqualTo(before));
        }

        [Test]
        public void QuiescentUnplayableBoardLosesOnceAndRestartClearsOutcome()
        {
            var session = Create(new SmallStagingLevel());
            var events = new List<GameOutcome>();
            session.OutcomeChanged += events.Add;
            Assert.That(session.Outcome, Is.EqualTo(GameOutcome.Playing));
            Assert.That(session.TapGarage(1).IsSuccess, Is.False);
            session.AdvanceTicks(1);
            Assert.That(session.Outcome, Is.EqualTo(GameOutcome.Lost));
            session.AdvanceTicks(5);
            Assert.That(events, Is.EqualTo(new[] { GameOutcome.Lost }));
            session.Restart();
            Assert.That(session.Outcome, Is.EqualTo(GameOutcome.Playing));
            Assert.That(events, Is.EqualTo(new[] { GameOutcome.Lost, GameOutcome.Playing }));
        }

        [Test]
        public void CirculatingCarsNeverTriggerQuiescentLoss()
        {
            var session = Create(Load(1));
            Assert.That(session.TapGarage(3).IsSuccess, Is.True);
            for (int i = 0; i < 100; i++)
            {
                session.AdvanceTicks(1);
                Assert.That(session.Outcome, Is.EqualTo(GameOutcome.Playing));
            }
        }

        [Test]
        public void LevelThreeGarageFiveWaitsAtGateAndResumesInOrder()
        {
            var level = Load(3);
            Assert.That(level.Circulation.Single(c => c.SourceGarageId == 5).SegmentIds[0], Is.EqualTo(313));
            var session = Create(level);
            var batch = session.TapGarage(5).Value.Cars.Select(c => c.Car.Id).ToArray();
            session.AdvanceTicks(5);
            Assert.That(session.IsTrafficGateOpen(501).Value, Is.False);
            Assert.That(session.GetTrafficCars().Where(c => c.GateId == 501).OrderBy(c => c.WaitingQueueRank)
                .Select(c => c.Release.Car.Id), Is.EqualTo(batch));
            session.Restart();
            batch = null;
            var crossed = new List<int>();
            foreach (var step in level.WinningTaps)
            {
                var release = session.TapGarage(step.GarageId);
                Assert.That(release.IsSuccess, Is.True);
                if (step.GarageId == 5 && batch == null)
                    batch = release.Value.Cars.Select(c => c.Car.Id).ToArray();
                for (int tick = 0; tick < step.TicksAfterTap; tick++)
                {
                    Assert.That(session.AdvanceTicks(1).IsSuccess, Is.True);
                    if (batch == null) continue;
                    foreach (var car in session.GetTrafficCars().Where(c => c.SegmentId == 313))
                    {
                        if (!batch.Contains(car.Release.Car.Id) || crossed.Contains(car.Release.Car.Id)) continue;
                        Assert.That(session.IsTrafficGateOpen(501).Value, Is.True);
                        crossed.Add(car.Release.Car.Id);
                    }
                }
            }
            Assert.That(session.IsTrafficGateOpen(501).Value, Is.True);
            Assert.That(session.GetGarage(101).Value.State, Is.EqualTo(GarageState.Completed));
            Assert.That(session.IsWon, Is.True);
            Assert.That(crossed, Is.EqualTo(batch));
            session.Restart();
            Assert.That(session.IsTrafficGateOpen(501).Value, Is.False);
            Assert.That(session.GetTrafficCars(), Is.Empty);
        }

        private sealed class SmallStagingLevel : IGameplayLevel
        {
            public DomainResult<BoardState> BuildRuntimeBoard()
            {
                var graph = RoadGraph.Create(new[] { new RoadNode(1), new RoadNode(2) },
                    new[] { new RoadSegment(11, 1, 2), new RoadSegment(12, 2, 1) }).Value;
                var roads = RoadNetwork.Create(graph, new[] { new GarageRoadConnection(1, 1, 1) },
                    new FixedRoute[0], new TrafficGateConfiguration[0]).Value;
                var settings = new TrafficConfiguration(new[] { new TrafficSegmentSettings(11, 8, 4, 0),
                    new TrafficSegmentSettings(12, 8, 4, 0) }, 2, 1, 1, 2, 1, 4, 4);
                return BoardState.CreateWithTraffic(new[] { new GarageConfiguration(1, 3, GarageState.Filling,
                    CarColor.Red, new[] { new Car(1, CarColor.Red), new Car(2, CarColor.Red) }, 1) },
                    roads, settings, new[] { new CirculationItinerary(1, new[] { 11, 12 }, new GarageEncounter[0]) });
            }
        }
    }
}
