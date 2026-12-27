using System.Collections.Generic;
using System.Linq;
using GarageSort.Domain;
using NUnit.Framework;

namespace GarageSort.Domain.Tests
{
    public sealed class TrafficSimulationTests
    {
        private static readonly int[] Ring = { 11, 12, 13, 14 };

        private static GarageConfiguration Garage(int id, int capacity, GarageState state,
            CarColor? color, params Car[] cars) =>
            new GarageConfiguration(id, capacity, state, color, cars, 4);

        private static Car Red(int id) => new Car(id, CarColor.Red);
        private static Car Blue(int id) => new Car(id, CarColor.Blue);

        private static TrafficConfiguration Settings(int gateCapacity = 4, int entryCapacity = 4) =>
            new TrafficConfiguration(Ring.Select(id => new TrafficSegmentSettings(id, 8, 4, 0)),
                2, 1, 1, 2, 1, entryCapacity, gateCapacity);

        private static BoardState Create(GarageConfiguration[] garages, int[] nodes,
            bool gate = false, int gateCapacity = 4, int entryCapacity = 4, bool encounters = true)
        {
            var graph = RoadGraph.Create(Enumerable.Range(1, 4).Select(i => new RoadNode(i)),
                Enumerable.Range(0, 4).Select(i => new RoadSegment(Ring[i], i + 1, (i + 1) % 4 + 1))).Value;
            var bindings = garages.Select((g, i) => new GarageRoadConnection(g.GarageId, nodes[i], nodes[i])).ToArray();
            var roads = RoadNetwork.Create(graph, bindings, new FixedRoute[0],
                gate ? new[] { new TrafficGateConfiguration(501, 13, 101) } : new TrafficGateConfiguration[0]).Value;
            var routes = garages.Select((g, i) =>
            {
                int start = nodes[i] - 1;
                var segments = Enumerable.Range(0, 4).Select(n => Ring[(start + n) % 4]).ToArray();
                var stops = new List<GarageEncounter>();
                if (encounters)
                {
                    stops.Add(new GarageEncounter(0, g.GarageId));
                    for (int n = 1; n < 4; n++)
                        for (int j = 0; j < garages.Length; j++)
                            if (nodes[j] == (start + n) % 4 + 1)
                                stops.Add(new GarageEncounter(n, garages[j].GarageId));
                }
                return new CirculationItinerary(g.GarageId, segments, stops);
            }).ToArray();
            var result = BoardState.CreateWithTraffic(garages, roads, Settings(gateCapacity, entryCapacity), routes);
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.Message);
            return result.Value;
        }

        private static void Tick(BoardState board, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                var result = board.AdvanceTrafficTick();
                Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.Message);
            }
        }

        private static void Until(BoardState board, System.Func<bool> condition, int limit = 200)
        {
            for (int i = 0; i < limit && !condition(); i++) Tick(board);
            Assert.That(condition(), Is.True, "Condition did not occur within the tick limit.");
        }

        private static void Ownership(BoardState board, params int[] ids)
        {
            var owned = board.GetGarages().SelectMany(g => g.Cars).Select(c => c.Id)
                .Concat(board.GetTrafficCars().Select(c => c.Release.Car.Id)).ToArray();
            Assert.That(owned.OrderBy(i => i), Is.EqualTo(ids.OrderBy(i => i)));
            Assert.That(owned.Distinct().Count(), Is.EqualTo(owned.Length));
        }

        private static string State(BoardState board) => board.TrafficTick + "|" +
            string.Join(";", board.GetTrafficCars().Select(c =>
                $"{c.Release.Car.Id},{c.State},{c.SegmentId},{c.Progress},{c.RouteIndex},{c.Lap},{c.GateId},{c.DestinationGarageId}")) + "|" +
            string.Join(";", board.GetGarages().Select(g =>
                $"{g.GarageId},{g.State},{g.AssignedColor}:" + string.Join(",", g.Cars.Select(c => c.Id))));

        [TestCase(TrafficState.ReleaseStaged)]
        [TestCase(TrafficState.OnRoad)]
        [TestCase(TrafficState.WaitingAtJunction)]
        [TestCase(TrafficState.WaitingAtTrafficGate)]
        [TestCase(TrafficState.WaitingForGarageEntry)]
        [TestCase(TrafficState.EnteringGarage)]
        public void RestartFromEachTrafficPhaseRestoresInitialBoard(TrafficState phase)
        {
            BoardState Make() => phase == TrafficState.WaitingAtTrafficGate
                ? Create(new[] {
                    Garage(1, 4, GarageState.Filling, CarColor.Blue, Blue(1), Blue(2), Blue(3)),
                    Garage(101, 2, GarageState.Filling, CarColor.Red, Red(101))
                }, new[] { 1, 2 }, gate: true)
                : JunctionBoard(blockSecond: phase == TrafficState.WaitingAtJunction);
            var board = Make();
            string initial = State(board);
            Assert.That(board.ReleaseBatch(1).IsSuccess, Is.True);
            Until(board, () => board.GetTrafficCars().Any(c => c.State == phase));
            var restarted = board.Restart();
            Assert.That(State(restarted), Is.EqualTo(initial));
            Assert.That(restarted.GetTrafficCars(), Is.Empty);
            foreach (var garage in restarted.GetGarages())
                Assert.That(restarted.GetReservationCount(garage.GarageId), Is.Zero);
            Assert.That(restarted.ReleaseBatch(1).IsSuccess, Is.True);
            var fresh = Make();
            Assert.That(fresh.ReleaseBatch(1).IsSuccess, Is.True);
            for (int i = 0; i < 30; i++)
            {
                Tick(restarted);
                Tick(fresh);
                Assert.That(State(restarted), Is.EqualTo(State(fresh)));
            }
        }

        [Test]
        public void LongRunningCongestionIsDeterministicAndRestartsCleanly()
        {
            BoardState Make(bool encounters) => Create(new[] {
                Garage(1, 4, GarageState.Filling, CarColor.Blue, Blue(1), Blue(2), Blue(3)),
                Garage(2, 4, GarageState.Filling, CarColor.Blue, Blue(4), Blue(5)),
                Garage(101, 2, GarageState.Filling, CarColor.Red, Red(101)),
                Garage(3, 4, GarageState.Filling, CarColor.Red, Red(6))
            }, new[] { 1, 2, 4, 1 }, gate: true, gateCapacity: 2, entryCapacity: 1, encounters: encounters);
            foreach (bool encounters in new[] { false, true })
            {
                var a = Make(encounters);
                var b = Make(encounters);
                string initial = State(a);
                foreach (int id in new[] { 1, 2, 3 })
                {
                    Assert.That(a.ReleaseBatch(id).IsSuccess, Is.True);
                    Assert.That(b.ReleaseBatch(id).IsSuccess, Is.True);
                }
                for (int tick = 0; tick < 5000; tick++)
                {
                    Tick(a); Tick(b);
                    if (tick % 25 != 0) continue;
                    Assert.That(State(a), Is.EqualTo(State(b)));
                    Ownership(a, 1, 2, 3, 4, 5, 6, 101);
                    foreach (var lane in a.GetTrafficCars().Where(c => c.SegmentId.HasValue).GroupBy(c => c.SegmentId))
                    {
                        var progress = lane.Select(c => c.Progress).OrderBy(p => p).ToArray();
                        for (int i = 1; i < progress.Length; i++)
                            Assert.That(progress[i] - progress[i - 1], Is.GreaterThanOrEqualTo(2));
                    }
                    foreach (var queue in a.GetTrafficCars().Where(c => c.WaitingQueueRank.HasValue)
                        .GroupBy(c => (c.State == TrafficState.WaitingAtTrafficGate ? 0 :
                            c.DestinationGarageId.HasValue ? 1 : 2, c.WaitingQueueId)))
                        Assert.That(queue.Select(c => c.WaitingQueueRank.Value).OrderBy(r => r),
                            Is.EqualTo(Enumerable.Range(0, queue.Count())));
                }
                var restarted = a.Restart();
                Assert.That(State(restarted), Is.EqualTo(initial));
                Assert.That(restarted.GetTrafficCars(), Is.Empty);
                foreach (var garage in restarted.GetGarages())
                    Assert.That(restarted.GetReservationCount(garage.GarageId), Is.Zero);
                Ownership(restarted, 1, 2, 3, 4, 5, 6, 101);
            }
        }

        [Test]
        public void TrafficConfigurationRejectsInvalidDistancesAndIncompleteLoops()
        {
            var garages = new[] { Garage(1, 2, GarageState.Filling, CarColor.Red, Red(1)) };
            var graph = RoadGraph.Create(new[] { new RoadNode(1), new RoadNode(2) },
                new[] { new RoadSegment(11, 1, 2), new RoadSegment(12, 2, 1) }).Value;
            var roads = RoadNetwork.Create(graph, new[] { new GarageRoadConnection(1, 1, 1) },
                new FixedRoute[0], new TrafficGateConfiguration[0]).Value;
            var settings = new[] { new TrafficSegmentSettings(11, 8, 4, 0), new TrafficSegmentSettings(12, 8, 4, 0) };
            var bad = new TrafficConfiguration(settings, 2, 1, 3, 2, 1, 4, 4);
            var loop = new[] { new CirculationItinerary(1, new[] { 11, 12 }, new GarageEncounter[0]) };
            Assert.That(BoardState.CreateWithTraffic(garages, roads, bad, loop).IsSuccess, Is.False);
            var good = new TrafficConfiguration(settings, 2, 1, 1, 2, 1, 4, 4);
            var broken = new[] { new CirculationItinerary(1, new[] { 11 }, new GarageEncounter[0]) };
            Assert.That(BoardState.CreateWithTraffic(garages, roads, good, broken).IsSuccess, Is.False);
            Assert.That(BoardState.CreateWithTraffic(garages, roads, good, new CirculationItinerary[0]).IsSuccess, Is.False);
            var missingEncounters = new[] { new CirculationItinerary(1, new[] { 11, 12 }, null) };
            Assert.That(BoardState.CreateWithTraffic(garages, roads, good, missingEncounters).IsSuccess, Is.False);
        }

        [Test]
        public void MultipleCarsKeepUniqueOwnershipAndDeterministicPositionsAcrossTicks()
        {
            BoardState Make() => Create(new[] {
                Garage(1, 4, GarageState.Filling, CarColor.Red, Red(1), Red(2), Red(3)),
                Garage(2, 4, GarageState.Empty, null)
            }, new[] { 1, 3 }, encounters: false);
            var a = Make();
            var b = Make();
            Assert.That(a.ReleaseBatch(1).IsSuccess, Is.True);
            Assert.That(b.ReleaseBatch(1).IsSuccess, Is.True);
            Assert.That(a.GetTrafficCars()[0].Itinerary.SourceGarageId, Is.EqualTo(1));
            for (int tick = 0; tick < 100; tick++)
            {
                Tick(a);
                Tick(b);
                Assert.That(State(a), Is.EqualTo(State(b)));
                Ownership(a, 1, 2, 3);
                foreach (var lane in a.GetTrafficCars().Where(c => c.SegmentId.HasValue).GroupBy(c => c.SegmentId))
                {
                    var positions = lane.Select(c => c.Progress).OrderBy(p => p).ToArray();
                    Assert.That(positions.Length, Is.LessThanOrEqualTo(4));
                    Assert.That(positions.All(p => p >= 1 && p <= 7), Is.True);
                    for (int i = 1; i < positions.Length; i++)
                        Assert.That(positions[i] - positions[i - 1], Is.GreaterThanOrEqualTo(2));
                }
            }
            Assert.That(a.GetTrafficCars().All(c => c.Lap > 0), Is.True);
        }

        [Test]
        public void EncounterOrderUsesFirstEligibleGarageAndAllowsOriginOnReturn()
        {
            var board = Create(new[] {
                Garage(1, 2, GarageState.Filling, CarColor.Red, Red(1)),
                Garage(2, 2, GarageState.Filling, CarColor.Blue, Blue(2)),
                Garage(3, 2, GarageState.Empty, null)
            }, new[] { 1, 2, 3 });
            board.ReleaseBatch(1);
            Until(board, () => board.GetGarage(3).Value.Cars.Count == 1);
            Assert.That(board.GetGarage(2).Value.Cars.Count, Is.EqualTo(1));
            Assert.That(board.GetGarage(3).Value.AssignedColor, Is.EqualTo(CarColor.Red));
            Ownership(board, 1, 2);

            var looping = Create(new[] {
                Garage(1, 2, GarageState.Filling, CarColor.Red, Red(1)),
                Garage(2, 2, GarageState.Filling, CarColor.Blue, Blue(2))
            }, new[] { 1, 2 });
            looping.ReleaseBatch(1);
            Until(looping, () => looping.GetGarage(1).Value.Cars.Any(c => c.Id == 1));
            Assert.That(looping.GetGarage(1).Value.AssignedColor, Is.EqualTo(CarColor.Red));
            looping.ReleaseBatch(2);
            Until(looping, () => looping.GetGarage(2).Value.Cars.Any(c => c.Id == 2));
            Ownership(looping, 1, 2);
        }

        [Test]
        public void RejectedOriginIsRetriedOnLaterLaps()
        {
            var board = Create(new[] {
                Garage(1, 2, GarageState.Filling, CarColor.Red, Red(1)),
                Garage(2, 2, GarageState.Filling, CarColor.Blue, Blue(2))
            }, new[] { 1, 2 });
            Assert.That(board.ReleaseBatch(1).IsSuccess, Is.True);
            Assert.That(board.TryReceive(1, Blue(99)).IsSuccess, Is.True);
            Until(board, () => board.GetTrafficCars().Any(c => c.Release.Car.Id == 1 && c.Lap >= 2));
            Assert.That(board.GetGarage(1).Value.Cars.Select(c => c.Id), Is.EqualTo(new[] { 99 }));
            Assert.That(board.ReleaseBatch(1).IsSuccess, Is.True);
            Until(board, () => board.GetGarage(1).Value.Cars.Any(c => c.Id == 1));
            Assert.That(board.GetGarage(1).Value.AssignedColor, Is.EqualTo(CarColor.Red));
            Ownership(board, 1, 2, 99);
        }

        [Test]
        public void OriginIsEligibleOnlyAfterReturningToItineraryStart()
        {
            BoardState Make() => Create(new[] {
                Garage(1, 4, GarageState.Filling, CarColor.Red, Red(1), Red(2)),
                Garage(2, 2, GarageState.Filling, CarColor.Blue, Blue(3))
            }, new[] { 1, 2 });
            var board = Make();
            var replay = Make();
            foreach (var b in new[] { board, replay })
            {
                Assert.That(b.ReleaseBatch(1).IsSuccess, Is.True);
                Tick(b, 5);
                Assert.That(b.GetGarage(1).Value.Cars, Is.Empty);
                Assert.That(b.GetTrafficCars().Count, Is.EqualTo(2));
            }
            Until(board, () => board.GetReservationCount(1) > 0);
            Assert.That(board.GetGarage(1).Value.Cars, Is.Empty);
            Until(board, () => board.GetGarage(1).Value.Cars.Count == 2);
            Assert.That(board.GetGarage(1).Value.Cars.Select(c => c.Id), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(board.GetGarage(1).Value.AssignedColor, Is.EqualTo(CarColor.Red));
            Tick(replay, (int)board.TrafficTick - 5);
            Assert.That(State(replay), Is.EqualTo(State(board)));
            var restarted = board.Restart();
            Assert.That(State(restarted), Is.EqualTo(State(Make())));
            Ownership(restarted, 1, 2, 3);
        }

        [Test]
        public void EmptyReservationLocksColorAndFinalSlotUntilCommit()
        {
            var board = Create(new[] {
                Garage(1, 2, GarageState.Filling, CarColor.Red, Red(1)),
                Garage(2, 1, GarageState.Empty, null),
                Garage(3, 2, GarageState.Filling, CarColor.Blue, Blue(3))
            }, new[] { 1, 2, 3 });
            board.ReleaseBatch(1);
            board.ReleaseBatch(3);
            Until(board, () => board.GetReservationCount(2) == 1);
            Assert.That(board.GetGarage(2).Value.State, Is.EqualTo(GarageState.Empty));
            Assert.That(board.TryReceive(2, new Car(99, CarColor.Blue)).IsSuccess, Is.False);
            Ownership(board, 1, 3);
            Until(board, () => board.GetGarage(2).Value.State == GarageState.Completed);
            Assert.That(board.GetReservationCount(2), Is.Zero);
            Assert.That(board.GetGarage(2).Value.Cars.Count, Is.EqualTo(1));
            Ownership(board, 1, 3);
        }

        [Test]
        public void MixedSourceReservationUsesNextExitColor()
        {
            var board = Create(new[] {
                Garage(1, 2, GarageState.Filling, CarColor.Blue, Blue(1)),
                Garage(2, 4, GarageState.MixedSource, null, Red(2), Blue(3))
            }, new[] { 1, 2 });
            board.ReleaseBatch(1);
            Tick(board, 12);
            Assert.That(board.GetGarage(2).Value.Cars.Select(c => c.Id), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(board.GetTrafficCars().Single().Lap, Is.Zero);
            Assert.That(board.TryReceive(1, Red(99)).IsSuccess, Is.True);
            board.ReleaseBatch(2);
            Until(board, () => board.GetGarage(2).Value.Cars.Any(c => c.Id == 1));
            Ownership(board, 1, 2, 3, 99);
        }

        private static BoardState JunctionBoard(bool blockSecond = false, int destinationCapacity = 1,
            int entryCapacity = 4, bool sameColor = false, bool admit = true, int junctionZone = 2,
            bool blockThird = false)
        {
            var garages = new[] {
                Garage(1, 2, GarageState.Filling, CarColor.Red, Red(1)),
                Garage(5, 2, GarageState.Filling, sameColor ? CarColor.Red : CarColor.Blue,
                    sameColor ? Red(5) : Blue(5)),
                Garage(2, destinationCapacity, GarageState.Empty, null)
            };
            var segments = new[] {
                new RoadSegment(11, 1, 2), new RoadSegment(12, 2, 3, blockSecond),
                new RoadSegment(13, 3, 4, blockThird), new RoadSegment(14, 4, 1), new RoadSegment(15, 1, 3)
            };
            var graph = RoadGraph.Create(Enumerable.Range(1, 4).Select(i => new RoadNode(i)), segments).Value;
            var roads = RoadNetwork.Create(graph, new[] {
                new GarageRoadConnection(1, 1, 1), new GarageRoadConnection(5, 1, 1),
                new GarageRoadConnection(2, 3, 3)
            }, new FixedRoute[0], new TrafficGateConfiguration[0]).Value;
            var settings = new TrafficConfiguration(segments.Select(s =>
                new TrafficSegmentSettings(s.Id, 8, 4, s.Id == 15 ? -1 : 0)), 2, 1, 1, junctionZone, 1, entryCapacity, 4);
            var routes = new[] {
                new CirculationItinerary(1, new[] { 11, 12, 13, 14 }, admit ? new[] { new GarageEncounter(2, 2) } : new GarageEncounter[0]),
                new CirculationItinerary(5, new[] { 15, 13, 14 }, admit ? new[] { new GarageEncounter(1, 2) } : new GarageEncounter[0]),
                new CirculationItinerary(2, new[] { 13, 14, 11, 12 }, new GarageEncounter[0])
            };
            return BoardState.CreateWithTraffic(garages, roads, settings, routes).Value;
        }

        [Test]
        public void JunctionUsesAuthoredPriorityAndOnlyOneCarEntersConflictZone()
        {
            var board = JunctionBoard();
            board.ReleaseBatch(1);
            board.ReleaseBatch(5);
            Tick(board);
            Assert.That(board.GetTrafficCars().Single(c => c.Release.Car.Id == 5).SegmentId, Is.EqualTo(15));
            Assert.That(board.GetTrafficCars().Single(c => c.Release.Car.Id == 1).State,
                Is.EqualTo(TrafficState.ReleaseStaged));
            Tick(board);
            Assert.That(board.GetTrafficCars().Single(c => c.Release.Car.Id == 1).State,
                Is.EqualTo(TrafficState.ReleaseStaged));
            Tick(board);
            Assert.That(board.GetTrafficCars().Single(c => c.Release.Car.Id == 1).State,
                Is.EqualTo(TrafficState.ReleaseStaged));
            Tick(board);
            Assert.That(board.GetTrafficCars().Single(c => c.Release.Car.Id == 1).SegmentId, Is.EqualTo(11));
            Ownership(board, 1, 5);
        }

        [Test]
        public void BlockedNextSegmentWaitsWithoutRerouting()
        {
            var board = JunctionBoard(true);
            board.ReleaseBatch(1);
            Tick(board, 40);
            var car = board.GetTrafficCars().Single();
            Assert.That(car.SegmentId, Is.EqualTo(11));
            Assert.That(car.Progress, Is.EqualTo(7));
            Assert.That(car.State, Is.EqualTo(TrafficState.WaitingAtJunction));
            Ownership(board, 1, 5);
        }

        [Test]
        public void JunctionRanksReflectArbitrationPriorityAndRemainStable()
        {
            var board = JunctionBoard(admit: false, blockThird: true);
            board.ReleaseBatch(1);
            board.ReleaseBatch(5);
            Tick(board, 40);
            for (int i = 0; i < 5; i++)
            {
                var waiting = board.GetTrafficCars().Where(c => c.State == TrafficState.WaitingAtJunction)
                    .OrderBy(c => c.WaitingQueueRank).ToArray();
                Assert.That(waiting.Select(c => c.Release.Car.Id), Is.EqualTo(new[] { 5, 1 }));
                Assert.That(waiting.Select(c => c.WaitingQueueId), Is.All.EqualTo(3));
                Assert.That(waiting.Select(c => c.WaitingQueueRank), Is.EqualTo(new int?[] { 0, 1 }));
                Tick(board);
            }
        }

        [Test]
        public void GateRanksAndResumptionFollowArrivalRatherThanReleaseSequence()
        {
            var board = Create(new[] {
                Garage(1, 3, GarageState.MixedSource, null, Blue(1), new Car(11, CarColor.Green)),
                Garage(2, 3, GarageState.MixedSource, null, Blue(2), new Car(22, CarColor.Green)),
                Garage(101, 2, GarageState.Filling, CarColor.Red, Red(101)),
                Garage(3, 2, GarageState.Filling, CarColor.Red, Red(103))
            }, new[] { 1, 2, 1, 4 }, gate: true, gateCapacity: 2);
            board.ReleaseBatch(1);
            board.ReleaseBatch(2);
            for (int i = 0; i < 60 && board.GetTrafficCars().Count(c => c.GateId == 501) < 2; i++) Tick(board);
            Assert.That(board.GetTrafficCars().Count(c => c.GateId == 501), Is.EqualTo(2), State(board));
            for (int i = 0; i < 4; i++)
            {
                var queue = board.GetTrafficCars().Where(c => c.GateId == 501)
                    .OrderBy(c => c.WaitingQueueRank).ToArray();
                Assert.That(queue.Select(c => c.Release.Car.Id), Is.EqualTo(new[] { 2, 1 }));
                Assert.That(queue.Select(c => c.WaitingQueueRank), Is.EqualTo(new int?[] { 0, 1 }));
                Tick(board);
            }
            board.ReleaseBatch(3);
            Until(board, () => board.IsTrafficGateOpen(501).Value);
            var crossed = new List<int>();
            for (int i = 0; i < 40 && crossed.Count < 2; i++)
            {
                Tick(board);
                foreach (var car in board.GetTrafficCars().Where(c => c.SegmentId == 13))
                    if ((car.Release.Car.Id == 1 || car.Release.Car.Id == 2) && !crossed.Contains(car.Release.Car.Id))
                        crossed.Add(car.Release.Car.Id);
            }
            Assert.That(crossed, Is.EqualTo(new[] { 2, 1 }));
        }

        [Test]
        public void EntryRanksPredictCommitOrderAcrossHoldingPhases()
        {
            var board = JunctionBoard(destinationCapacity: 2, sameColor: true);
            board.ReleaseBatch(1);
            Tick(board, 7);
            board.ReleaseBatch(5);
            bool sawMultiple = false;
            for (int i = 0; i < 60; i++)
            {
                var entries = board.GetTrafficCars().Where(c => c.DestinationGarageId == 2)
                    .OrderBy(c => c.WaitingQueueRank).ToArray();
                sawMultiple |= entries.Length > 1;
                Assert.That(entries.Select(c => c.WaitingQueueRank),
                    Is.EqualTo(Enumerable.Range(0, entries.Length).Select(n => (int?)n)));
                var committing = entries.Where(c => c.State == TrafficState.EnteringGarage)
                    .Select(c => c.Release.Car.Id).ToArray();
                var before = board.GetGarage(2).Value.Cars.Count;
                Tick(board);
                Assert.That(board.GetGarage(2).Value.Cars.Skip(before).Select(c => c.Id), Is.EqualTo(committing));
            }
            Assert.That(sawMultiple, Is.True);
            Assert.That(board.GetGarage(2).Value.Cars.Count, Is.EqualTo(2));
        }

        [Test]
        public void JunctionRemainsOccupiedUntilCarClearsItsLogicalZone()
        {
            var board = JunctionBoard(admit: false, junctionZone: 4);
            board.ReleaseBatch(1);
            Tick(board, 7);
            board.ReleaseBatch(5);
            Tick(board, 11);
            var first = board.GetTrafficCars().Single(c => c.Release.Car.Id == 5);
            Assert.That(first.SegmentId, Is.EqualTo(13));
            Assert.That(first.Progress, Is.LessThan(5));
            Assert.That(board.GetTrafficCars().Count(c => c.SegmentId == 13), Is.EqualTo(1));
            Until(board, () => board.GetTrafficCars().Count(c => c.SegmentId == 13) == 2);
            Assert.That(board.GetTrafficCars().Single(c => c.Release.Car.Id == 5).Progress,
                Is.GreaterThanOrEqualTo(5));
            Ownership(board, 1, 5);
        }

        [Test]
        public void SimultaneousArrivalsReserveOnlyOneFinalSlot()
        {
            var board = JunctionBoard();
            board.ReleaseBatch(1);
            Tick(board, 7);
            board.ReleaseBatch(5);
            Until(board, () => board.GetReservationCount(2) > 0);
            Assert.That(board.GetReservationCount(2), Is.EqualTo(1));
            Assert.That(board.GetTrafficCars().Single(c => c.DestinationGarageId == 2).Release.Car.Id,
                Is.EqualTo(5));
            Until(board, () => board.GetGarage(2).Value.State == GarageState.Completed);
            Assert.That(board.GetGarage(2).Value.Cars.Single().Id, Is.EqualTo(5));
            Assert.That(board.GetReservationCount(2), Is.Zero);
            Ownership(board, 1, 5);
        }

        [Test]
        public void EntryHoldingCapacityLimitsReservationsEvenWithFreeGarageSlots()
        {
            var board = JunctionBoard(destinationCapacity: 2, entryCapacity: 1, sameColor: true);
            board.ReleaseBatch(1);
            Tick(board, 7);
            board.ReleaseBatch(5);
            Until(board, () => board.GetReservationCount(2) == 1);
            Assert.That(board.GetTrafficCars().Single(c => c.DestinationGarageId == 2).Release.Car.Id,
                Is.EqualTo(5));
            Tick(board);
            Assert.That(board.GetReservationCount(2), Is.EqualTo(1));
            Ownership(board, 1, 5);
        }

        [Test]
        public void ReservedMixedSourceAdmissionSurvivesExitColorChange()
        {
            var board = Create(new[] {
                Garage(1, 2, GarageState.Filling, CarColor.Red, Red(1)),
                Garage(2, 4, GarageState.MixedSource, null, Red(2), Blue(3))
            }, new[] { 1, 2 });
            board.ReleaseBatch(1);
            Until(board, () => board.GetReservationCount(2) == 1);
            Assert.That(board.ReleaseBatch(2).IsSuccess, Is.True);
            Tick(board, 2);
            Assert.That(board.GetGarage(2).Value.Cars.Select(c => c.Id), Is.EqualTo(new[] { 3, 1 }));
            Assert.That(board.GetReservationCount(2), Is.Zero);
            Ownership(board, 1, 2, 3);
        }

        [Test]
        public void FullGateHoldingLeavesFollowingCarsOnTheRoad()
        {
            var board = Create(new[] {
                Garage(1, 4, GarageState.Filling, CarColor.Blue, Blue(1), Blue(2), Blue(3)),
                Garage(101, 2, GarageState.Filling, CarColor.Red, Red(101))
            }, new[] { 1, 2 }, gate: true, gateCapacity: 1);
            board.ReleaseBatch(1);
            Tick(board, 60);
            var traffic = board.GetTrafficCars();
            Assert.That(traffic.Count(c => c.GateId == 501), Is.EqualTo(1));
            Assert.That(traffic.Any(c => c.SegmentId == 12 && c.Progress == 7), Is.True);
            Ownership(board, 1, 2, 3, 101);
        }

        [Test]
        public void ClosedGateQueuesFifoAndRestartClearsTrafficAndReservations()
        {
            var board = Create(new[] {
                Garage(1, 4, GarageState.Filling, CarColor.Blue, Blue(1), Blue(2), Blue(3)),
                Garage(101, 2, GarageState.Filling, CarColor.Red, Red(101)),
                Garage(3, 2, GarageState.Filling, CarColor.Red, Red(103))
            }, new[] { 3, 2, 1 }, gate: true, gateCapacity: 2);
            board.ReleaseBatch(1);
            Tick(board, 8);
            Assert.That(board.GetTrafficCars().Where(c => c.State == TrafficState.WaitingAtTrafficGate)
                .Select(c => c.Release.Car.Id), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(board.GetTrafficCars().Single(c => c.Release.Car.Id == 3).State,
                Is.EqualTo(TrafficState.ReleaseStaged));
            Assert.That(board.IsTrafficGateOpen(501).Value, Is.False);
            board.ReleaseBatch(3);
            Until(board, () => board.IsTrafficGateOpen(501).Value);
            Until(board, () => board.GetTrafficCars().Any(c => c.Release.Car.Id == 1 && c.SegmentId == 13));
            Assert.That(board.GetTrafficCars().Any(c => c.Release.Car.Id == 2 && c.SegmentId == 13), Is.False);
            Ownership(board, 1, 2, 3, 101, 103);
            var restarted = board.Restart();
            Assert.That(restarted.TrafficTick, Is.Zero);
            Assert.That(restarted.GetTrafficCars(), Is.Empty);
            Assert.That(restarted.GetReservationCount(101), Is.Zero);
            Assert.That(restarted.IsTrafficGateOpen(501).Value, Is.False);
            Assert.That(State(restarted), Is.EqualTo(State(Create(new[] {
                Garage(1, 4, GarageState.Filling, CarColor.Blue, Blue(1), Blue(2), Blue(3)),
                Garage(101, 2, GarageState.Filling, CarColor.Red, Red(101)),
                Garage(3, 2, GarageState.Filling, CarColor.Red, Red(103))
            }, new[] { 3, 2, 1 }, gate: true, gateCapacity: 2))));
            Ownership(restarted, 1, 2, 3, 101, 103);
        }
    }
}
