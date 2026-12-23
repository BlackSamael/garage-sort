using System.Collections.Generic;
using GarageSort.Application;
using NUnit.Framework;

namespace GarageSort.Domain.Tests
{
    public sealed class RoadTransferTests
    {
        [Test]
        public void RoadGraphRejectsDuplicateNodeIdsAndMissingSegmentEndpoints()
        {
            var duplicateNodes = RoadGraph.Create(
                new[] { new RoadNode(1), new RoadNode(1) },
                new RoadSegment[0]);
            var missingEndpoint = RoadGraph.Create(
                new[] { new RoadNode(1) },
                new[] { new RoadSegment(10, 1, 2) });

            AssertFailure(duplicateNodes, DomainErrorCode.InvalidRoadConfiguration);
            AssertFailure(missingEndpoint, DomainErrorCode.InvalidRoadConfiguration);
        }

        [Test]
        public void RoadNetworkRejectsMissingRouteNodeOrSegmentReferences()
        {
            var graph = Graph(new RoadSegment(11, 1, 2));
            var connections = BasicConnections();
            var missingNode = RoadNetwork.Create(graph, connections,
                new[] { new FixedRoute(1, 2, new[] { 1, 99 }, new[] { 11 }) },
                new TrafficGateConfiguration[0]);
            var missingSegment = RoadNetwork.Create(graph, connections,
                new[] { new FixedRoute(1, 2, new[] { 1, 2 }, new[] { 99 }) },
                new TrafficGateConfiguration[0]);

            AssertFailure(missingNode, DomainErrorCode.InvalidRoute);
            AssertFailure(missingSegment, DomainErrorCode.InvalidRoute);
        }

        [Test]
        public void RoadNetworkRejectsWrongDirectedConnectivityAndGarageEndpoints()
        {
            var reverseGraph = Graph(new RoadSegment(11, 2, 1));
            var twoNodeConnections = new[]
            {
                new GarageRoadConnection(1, 1, 1),
                new GarageRoadConnection(2, 2, 2)
            };
            var wrongDirection = RoadNetwork.Create(reverseGraph, twoNodeConnections,
                new[] { new FixedRoute(1, 2, new[] { 1, 2 }, new[] { 11 }) },
                new TrafficGateConfiguration[0]);
            var wrongEndpoint = RoadNetwork.Create(Graph(new RoadSegment(11, 1, 2)), BasicConnections(),
                new[] { new FixedRoute(1, 2, new[] { 2, 3 }, new[] { 11 }) },
                new TrafficGateConfiguration[0]);

            AssertFailure(wrongDirection, DomainErrorCode.InvalidRoute);
            AssertFailure(wrongEndpoint, DomainErrorCode.InvalidRoute);
        }

        [Test]
        public void RoadNetworkRejectsDuplicateDirectedRoutePair()
        {
            var route = new FixedRoute(1, 2, new[] { 1, 2 }, new[] { 11 });
            var result = RoadNetwork.Create(Graph(new RoadSegment(11, 1, 2)), BasicConnections(),
                new[] { route, route }, new TrafficGateConfiguration[0]);

            AssertFailure(result, DomainErrorCode.InvalidRoute);
        }

        [Test]
        public void FixedRouteCanSelectAmongMultipleDirectGarageNodeConnections()
        {
            var graph = RoadGraph.Create(
                new[] { new RoadNode(1), new RoadNode(2), new RoadNode(3), new RoadNode(4), new RoadNode(5) },
                new[] { new RoadSegment(11, 1, 2), new RoadSegment(12, 2, 3) }).Value;
            var connections = new[]
            {
                new GarageRoadConnection(1, new[] { 4 }, new[] { 1, 5 }),
                new GarageRoadConnection(2, new[] { 3, 4 }, new[] { 2 })
            };

            var result = RoadNetwork.Create(graph, connections,
                new[] { new FixedRoute(1, 2, new[] { 1, 2, 3 }, new[] { 11, 12 }) },
                new TrafficGateConfiguration[0]);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
        }

        [Test]
        public void BoardCreationRequiresDirectConnectionForEveryGarage()
        {
            var result = BoardState.Create(new[]
            {
                Config(1, 3, GarageState.MixedSource, null, new Car(1, CarColor.Red)),
                Config(2, 3, GarageState.Empty, null)
            }, Network());

            AssertFailure(result, DomainErrorCode.InvalidRoadConfiguration);
        }

        [Test]
        public void BeginTransferRemovesOnlyExitNearestCarAndReservesDestinationCapacity()
        {
            var board = CreateBoard(
                Config(1, 4, GarageState.MixedSource, null,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Blue)),
                Config(2, 3, GarageState.Filling, CarColor.Red, new Car(20, CarColor.Red)),
                Config(3, 2, GarageState.Empty, null));

            var result = board.BeginTransfer(1, 2);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            Assert.That(result.Value.Car.Id, Is.EqualTo(1));
            Assert.That(result.Value.SourceQueueIndex, Is.Zero);
            Assert.That(result.Value.Route.OrderedNodeIds, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(board.GetGarage(1).Value.Cars.Count, Is.EqualTo(1));
            Assert.That(board.GetGarage(1).Value.Cars[0].Id, Is.EqualTo(2));
            Assert.That(board.GetReservedCapacity(2).Value, Is.EqualTo(1));
            Assert.That(board.GetGarage(2).Value.Cars.Count, Is.EqualTo(1));
            Assert.That(board.ActiveTransfer.Car.Id, Is.EqualTo(1));
        }

        [Test]
        public void CanBeginTransferPreviewsLegalityWithoutChangingBoardState()
        {
            var board = StandardBoard();
            var before = board.GetGarages();
            var coordinator = new TransferCoordinator(board);

            var preview = coordinator.CanBeginTransfer(1, 2);

            Assert.That(preview.IsSuccess, Is.True, preview.IsSuccess ? string.Empty : preview.Error.Message);
            AssertGaragesEqual(before, coordinator.Board.GetGarages());
            Assert.That(coordinator.Board.HasActiveTransfer, Is.False);
            Assert.That(coordinator.Board.GetReservedCapacity(2).Value, Is.Zero);
        }

        [Test]
        public void BoardOutcomeReportsLoseOnlyWhenUnsortedCarsHaveNoLegalTransfer()
        {
            var graph = RoadGraph.Create(
                new[] { new RoadNode(1), new RoadNode(2) },
                new[] { new RoadSegment(11, 1, 2) }).Value;
            var network = RoadNetwork.Create(graph,
                new[] { new GarageRoadConnection(1, 1, 1), new GarageRoadConnection(2, 2, 2) },
                new[] { new FixedRoute(1, 2, new[] { 1, 2 }, new[] { 11 }) },
                new TrafficGateConfiguration[0]).Value;
            var board = CreateBoardWithNetwork(new[]
            {
                Config(1, 2, GarageState.MixedSource, null, new Car(1, CarColor.Red)),
                Config(2, 1, GarageState.Completed, CarColor.Blue, new Car(2, CarColor.Blue))
            }, network);

            Assert.That(board.HasLegalTransfer(), Is.False);
            Assert.That(board.IsLost, Is.True);
            Assert.That(board.IsWon, Is.False);

            var playable = StandardBoard();
            Assert.That(playable.HasLegalTransfer(), Is.True);
            Assert.That(playable.IsLost, Is.False);
            var active = playable.BeginTransfer(1, 2).Value;
            Assert.That(playable.IsLost, Is.False);
            Assert.That(playable.CancelTransfer(active.OperationId).IsSuccess, Is.True);
        }

        [Test]
        public void SecondTransferAndBoardMutationsAreRejectedWhileTransferIsActive()
        {
            var board = StandardBoard();
            var started = board.BeginTransfer(1, 2);
            var before = board.GetGarages();

            var second = board.BeginTransfer(1, 2);
            var receive = board.TryReceive(3, new Car(90, CarColor.Red));
            var release = board.TryReleaseNextCar(1);

            AssertFailure(second, DomainErrorCode.TransferInProgress);
            Assert.That(receive.Error.Code, Is.EqualTo(DomainErrorCode.TransferInProgress));
            Assert.That(release.Error.Code, Is.EqualTo(DomainErrorCode.TransferInProgress));
            AssertGaragesEqual(before, board.GetGarages());
            Assert.That(board.ActiveTransfer.OperationId, Is.EqualTo(started.Value.OperationId));
        }

        [Test]
        public void RoutedBoardRejectsDirectReceiveAndReleaseOutsideTransferLifecycle()
        {
            var board = StandardBoard();
            var before = board.GetGarages();

            var receive = board.TryReceive(3, new Car(90, CarColor.Red));
            var release = board.TryReleaseNextCar(1);

            Assert.That(receive.Error.Code, Is.EqualTo(DomainErrorCode.TransferRequired));
            Assert.That(release.Error.Code, Is.EqualTo(DomainErrorCode.TransferRequired));
            AssertGaragesEqual(before, board.GetGarages());
        }

        [Test]
        public void BeginTransferWithoutConfiguredDirectedPairFailsWithoutMutation()
        {
            var board = CreateBoardWithNetwork(StandardConfigurations(), Network(includeMainRoute: false));
            var before = board.GetGarages();

            var result = board.BeginTransfer(1, 2);

            AssertFailure(result, DomainErrorCode.NoConfiguredRoute);
            AssertGaragesEqual(before, board.GetGarages());
            Assert.That(board.HasActiveTransfer, Is.False);
            Assert.That(board.GetReservedCapacity(2).Value, Is.Zero);
        }

        [Test]
        public void BeginTransferRejectsMissingSameEmptyCompletedAndFullEndpointsWithoutMutation()
        {
            var board = StandardBoard();
            var before = board.GetGarages();

            AssertFailure(board.BeginTransfer(99, 2), DomainErrorCode.GarageNotFound);
            AssertFailure(board.BeginTransfer(1, 99), DomainErrorCode.GarageNotFound);
            AssertFailure(board.BeginTransfer(1, 1), DomainErrorCode.InvalidTransfer);
            AssertGaragesEqual(before, board.GetGarages());

            var emptySource = CreateBoardWithNetwork(new[]
            {
                Config(1, 3, GarageState.Empty, null),
                Config(2, 3, GarageState.Empty, null),
                Config(3, 2, GarageState.Empty, null)
            }, Network());
            AssertFailure(emptySource.BeginTransfer(1, 2), DomainErrorCode.GarageEmpty);

            var completedSource = CreateBoardWithNetwork(new[]
            {
                Config(1, 1, GarageState.Completed, CarColor.Red, new Car(1, CarColor.Red)),
                Config(2, 3, GarageState.Empty, null),
                Config(3, 2, GarageState.Empty, null)
            }, Network());
            AssertFailure(completedSource.BeginTransfer(1, 2), DomainErrorCode.GarageCompleted);

            var completedDestination = CreateBoardWithNetwork(new[]
            {
                Config(1, 3, GarageState.MixedSource, null, new Car(1, CarColor.Red)),
                Config(2, 1, GarageState.Completed, CarColor.Red, new Car(20, CarColor.Red)),
                Config(3, 2, GarageState.Empty, null)
            }, Network());
            AssertFailure(completedDestination.BeginTransfer(1, 2), DomainErrorCode.GarageCompleted);

            var fullMixedDestination = CreateBoardWithNetwork(new[]
            {
                Config(1, 3, GarageState.MixedSource, null, new Car(1, CarColor.Red)),
                Config(2, 2, GarageState.MixedSource, null,
                    new Car(20, CarColor.Red), new Car(21, CarColor.Blue)),
                Config(3, 2, GarageState.Empty, null)
            }, Network());
            AssertFailure(fullMixedDestination.BeginTransfer(1, 2), DomainErrorCode.GarageFull);
        }

        [Test]
        public void BeginTransferRejectsColorMismatchWithoutMutation()
        {
            var board = CreateBoardWithNetwork(new[]
            {
                Config(1, 3, GarageState.MixedSource, null,
                    new Car(1, CarColor.Blue), new Car(2, CarColor.Red)),
                Config(2, 3, GarageState.Filling, CarColor.Red, new Car(20, CarColor.Red)),
                Config(3, 2, GarageState.Empty, null)
            }, Network());
            var before = board.GetGarages();

            var result = board.BeginTransfer(1, 2);

            AssertFailure(result, DomainErrorCode.ColorMismatch);
            AssertGaragesEqual(before, board.GetGarages());
            Assert.That(board.HasActiveTransfer, Is.False);
            Assert.That(board.GetReservedCapacity(2).Value, Is.Zero);
        }

        [Test]
        public void BlockedSegmentRejectsBeginWithoutMutation()
        {
            var network = Network(blockMainRoute: true);
            var board = CreateBoardWithNetwork(StandardConfigurations(), network);
            var before = board.GetGarages();

            var result = board.BeginTransfer(1, 2);

            AssertFailure(result, DomainErrorCode.RoadBlocked);
            AssertGaragesEqual(before, board.GetGarages());
            Assert.That(board.HasActiveTransfer, Is.False);
        }

        [Test]
        public void ClosedTrafficGateBlocksRouteAndCompletionOpensIt()
        {
            var configs = new[]
            {
                Config(1, 4, GarageState.MixedSource, null,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Red)),
                Config(2, 2, GarageState.Filling, CarColor.Red, new Car(20, CarColor.Red)),
                Config(3, 2, GarageState.Empty, null)
            };
            var network = Network(includeMainRoute: true, includeGatedRoute: true, gateOnSecondSegment: true);
            var board = CreateBoardWithNetwork(configs, network);

            Assert.That(board.IsTrafficGateOpen(50).Value, Is.False);
            var blocked = board.BeginTransfer(1, 3);
            AssertFailure(blocked, DomainErrorCode.RoadBlocked);
            Assert.That(board.GetGarage(1).Value.Cars.Count, Is.EqualTo(2));
            Assert.That(board.GetReservedCapacity(3).Value, Is.Zero);

            var unlockTransfer = board.BeginTransfer(1, 2);
            Assert.That(unlockTransfer.IsSuccess, Is.True, unlockTransfer.IsSuccess ? string.Empty : unlockTransfer.Error.Message);
            Assert.That(board.CompleteTransfer(unlockTransfer.Value.OperationId).IsSuccess, Is.True);
            Assert.That(board.GetGarage(2).Value.State, Is.EqualTo(GarageState.Completed));
            Assert.That(board.IsTrafficGateOpen(50).Value, Is.True);

            var throughGate = board.BeginTransfer(1, 3);
            Assert.That(throughGate.IsSuccess, Is.True, throughGate.IsSuccess ? string.Empty : throughGate.Error.Message);
        }

        [Test]
        public void CompletionAppendsAtFarEndAndConsumesReservation()
        {
            var board = StandardBoard();
            var start = board.BeginTransfer(1, 2).Value;

            var complete = board.CompleteTransfer(start.OperationId);

            Assert.That(complete.IsSuccess, Is.True);
            var destination = board.GetGarage(2).Value;
            Assert.That(destination.Cars.Count, Is.EqualTo(2));
            Assert.That(destination.Cars[0].Id, Is.EqualTo(20));
            Assert.That(destination.Cars[1].Id, Is.EqualTo(1));
            Assert.That(board.GetReservedCapacity(2).Value, Is.Zero);
            Assert.That(board.HasActiveTransfer, Is.False);
        }

        [Test]
        public void CompletionAppliesConfiguredCapacityAndUniformityRules()
        {
            var configs = new[]
            {
                Config(1, 3, GarageState.MixedSource, null,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Blue)),
                Config(2, 2, GarageState.Filling, CarColor.Red, new Car(20, CarColor.Red)),
                Config(3, 2, GarageState.Empty, null)
            };
            var board = CreateBoardWithNetwork(configs, Network());

            var transfer = board.BeginTransfer(1, 2).Value;
            Assert.That(board.CompleteTransfer(transfer.OperationId).IsSuccess, Is.True);

            Assert.That(board.GetGarage(2).Value.State, Is.EqualTo(GarageState.Completed));
            Assert.That(board.GetGarage(2).Value.AssignedColor, Is.EqualTo(CarColor.Red));
        }

        [Test]
        public void FullUniformMixedSourceBecomesCompletedOnTransferCompletion()
        {
            var configs = new[]
            {
                Config(1, 3, GarageState.MixedSource, null,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Blue)),
                Config(2, 2, GarageState.MixedSource, null, new Car(20, CarColor.Red)),
                Config(3, 2, GarageState.Empty, null)
            };
            var board = CreateBoardWithNetwork(configs, Network());

            var transfer = board.BeginTransfer(1, 2).Value;
            Assert.That(board.CompleteTransfer(transfer.OperationId).IsSuccess, Is.True);

            Assert.That(board.GetGarage(2).Value.State, Is.EqualTo(GarageState.Completed));
            Assert.That(board.GetGarage(2).Value.AssignedColor, Is.EqualTo(CarColor.Red));
        }

        [Test]
        public void CancellationRestoresExactSourceOrderStateAndColorAndReleasesReservation()
        {
            var board = CreateBoardWithNetwork(new[]
            {
                Config(1, 4, GarageState.Filling, CarColor.Red,
                    new Car(1, CarColor.Red), new Car(2, CarColor.Red), new Car(3, CarColor.Red)),
                Config(2, 3, GarageState.Empty, null),
                Config(3, 2, GarageState.Empty, null)
            }, Network());

            var transfer = board.BeginTransfer(1, 2).Value;
            Assert.That(board.GetGarage(1).Value.Cars[0].Id, Is.EqualTo(2));
            Assert.That(board.CancelTransfer(transfer.OperationId).IsSuccess, Is.True);

            var source = board.GetGarage(1).Value;
            Assert.That(source.State, Is.EqualTo(GarageState.Filling));
            Assert.That(source.AssignedColor, Is.EqualTo(CarColor.Red));
            Assert.That(source.Cars[0].Id, Is.EqualTo(1));
            Assert.That(source.Cars[1].Id, Is.EqualTo(2));
            Assert.That(source.Cars[2].Id, Is.EqualTo(3));
            Assert.That(board.GetReservedCapacity(2).Value, Is.Zero);
            Assert.That(board.HasActiveTransfer, Is.False);
        }

        [Test]
        public void CancellationRestoresLastCarFillingStateAndAssignedColor()
        {
            var board = CreateBoardWithNetwork(new[]
            {
                Config(1, 3, GarageState.Filling, CarColor.Green, new Car(1, CarColor.Green)),
                Config(2, 2, GarageState.Empty, null),
                Config(3, 2, GarageState.Empty, null)
            }, Network());

            var transfer = board.BeginTransfer(1, 2).Value;
            Assert.That(board.GetGarage(1).Value.State, Is.EqualTo(GarageState.Empty));
            Assert.That(board.GetGarage(1).Value.AssignedColor, Is.Null);
            Assert.That(board.CancelTransfer(transfer.OperationId).IsSuccess, Is.True);

            Assert.That(board.GetGarage(1).Value.State, Is.EqualTo(GarageState.Filling));
            Assert.That(board.GetGarage(1).Value.AssignedColor, Is.EqualTo(CarColor.Green));
            Assert.That(board.GetGarage(1).Value.Cars[0].Id, Is.EqualTo(1));
        }

        [Test]
        public void InvalidOperationIdDoesNotMutateTransferOrReservation()
        {
            var board = StandardBoard();
            var active = board.BeginTransfer(1, 2).Value;
            var before = board.GetGarages();
            var wrongId = board.BeginTransfer(1, 2);
            AssertFailure(wrongId, DomainErrorCode.TransferInProgress);
            var wrongOperation = default(TransferOperationId);

            var complete = board.CompleteTransfer(wrongOperation);
            var cancel = board.CancelTransfer(wrongOperation);

            Assert.That(complete.Error.Code, Is.EqualTo(DomainErrorCode.StaleOperationId));
            Assert.That(cancel.Error.Code, Is.EqualTo(DomainErrorCode.StaleOperationId));
            AssertGaragesEqual(before, board.GetGarages());
            Assert.That(board.ActiveTransfer.OperationId, Is.EqualTo(active.OperationId));
            Assert.That(board.GetReservedCapacity(2).Value, Is.EqualTo(1));
        }

        [Test]
        public void DuplicateCallbacksAreRejectedWithoutMutation()
        {
            var board = StandardBoard();
            var operation = board.BeginTransfer(1, 2).Value.OperationId;
            Assert.That(board.CompleteTransfer(operation).IsSuccess, Is.True);
            var afterComplete = board.GetGarages();

            var duplicateComplete = board.CompleteTransfer(operation);
            var competingCancel = board.CancelTransfer(operation);

            Assert.That(duplicateComplete.Error.Code, Is.EqualTo(DomainErrorCode.NoActiveTransfer));
            Assert.That(competingCancel.Error.Code, Is.EqualTo(DomainErrorCode.NoActiveTransfer));
            AssertGaragesEqual(afterComplete, board.GetGarages());
            Assert.That(board.GetReservedCapacity(2).Value, Is.Zero);
        }

        [Test]
        public void RestartDuringTransferRestoresOriginalStateAndMakesOldCallbackStale()
        {
            var board = StandardBoard();
            var initial = board.GetGarages();
            var operation = board.BeginTransfer(1, 2).Value.OperationId;
            Assert.That(board.GetReservedCapacity(2).Value, Is.EqualTo(1));

            var restarted = board.Restart();

            Assert.That(restarted.HasActiveTransfer, Is.False);
            Assert.That(restarted.GetReservedCapacity(2).Value, Is.Zero);
            AssertGaragesEqual(initial, restarted.GetGarages());
            Assert.That(restarted.CompleteTransfer(operation).Error.Code, Is.EqualTo(DomainErrorCode.NoActiveTransfer));

            var nextOperation = restarted.BeginTransfer(1, 2).Value.OperationId;
            Assert.That(nextOperation, Is.Not.EqualTo(operation));
            Assert.That(restarted.CancelTransfer(operation).Error.Code, Is.EqualTo(DomainErrorCode.StaleOperationId));
            Assert.That(restarted.ActiveTransfer.OperationId, Is.EqualTo(nextOperation));
        }

        [Test]
        public void ApplicationCoordinatorPassesOperationIdsAndRestartsDomainBoard()
        {
            var coordinator = new TransferCoordinator(StandardBoard());
            var transfer = coordinator.BeginTransfer(1, 2);
            Assert.That(transfer.IsSuccess, Is.True);
            Assert.That(coordinator.ActiveTransfer.OperationId, Is.EqualTo(transfer.Value.OperationId));
            Assert.That(coordinator.CompleteTransfer(transfer.Value.OperationId).IsSuccess, Is.True);
            Assert.That(coordinator.CompleteTransfer(transfer.Value.OperationId).Error.Code,
                Is.EqualTo(DomainErrorCode.NoActiveTransfer));

            var oldBoard = coordinator.Board;
            var restarted = coordinator.Restart();
            Assert.That(coordinator.Board, Is.SameAs(restarted));
            Assert.That(restarted, Is.Not.SameAs(oldBoard));
        }

        [Test]
        public void OwnershipAndCapacityInvariantHoldAcrossBeginCompleteCancelAndRestart()
        {
            var board = StandardBoard();
            var initialCarIds = CollectCarIds(board);
            AssertOwnership(board, initialCarIds);

            var transfer = board.BeginTransfer(1, 2).Value;
            AssertOwnership(board, initialCarIds);
            Assert.That(board.GetGarage(2).Value.Cars.Count + board.GetReservedCapacity(2).Value,
                Is.LessThanOrEqualTo(board.GetGarage(2).Value.Capacity));
            Assert.That(board.CancelTransfer(transfer.OperationId).IsSuccess, Is.True);
            AssertOwnership(board, initialCarIds);

            var second = board.BeginTransfer(1, 2).Value;
            Assert.That(board.CompleteTransfer(second.OperationId).IsSuccess, Is.True);
            AssertOwnership(board, initialCarIds);
            AssertOwnership(board.Restart(), initialCarIds);
        }

        private static BoardState StandardBoard() => CreateBoardWithNetwork(StandardConfigurations(), Network());

        private static GarageConfiguration[] StandardConfigurations() => new[]
        {
            Config(1, 4, GarageState.MixedSource, null,
                new Car(1, CarColor.Red), new Car(2, CarColor.Blue)),
            Config(2, 3, GarageState.Filling, CarColor.Red, new Car(20, CarColor.Red)),
            Config(3, 2, GarageState.Empty, null)
        };

        private static RoadNetwork Network(bool includeMainRoute = true, bool includeGatedRoute = false,
            bool blockMainRoute = false, bool gateOnSecondSegment = false)
        {
            var segments = new List<RoadSegment>
            {
                new RoadSegment(11, 1, 2, blockMainRoute),
                new RoadSegment(12, 2, 3),
                new RoadSegment(13, 2, 4)
            };
            var graph = RoadGraph.Create(
                new[] { new RoadNode(1), new RoadNode(2), new RoadNode(3), new RoadNode(4) },
                segments).Value;
            var routes = new List<FixedRoute>();
            if (includeMainRoute)
                routes.Add(new FixedRoute(1, 2, new[] { 1, 2, 3 }, new[] { 11, 12 }));
            if (includeGatedRoute)
                routes.Add(new FixedRoute(1, 3, new[] { 1, 2, 4 }, new[] { 11, 13 }));
            var gates = gateOnSecondSegment
                ? new[] { new TrafficGateConfiguration(50, 13, 2) }
                : new TrafficGateConfiguration[0];
            var result = RoadNetwork.Create(graph, BasicConnections(), routes, gates);
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            return result.Value;
        }

        private static GarageRoadConnection[] BasicConnections() => new[]
        {
            new GarageRoadConnection(1, 1, 1),
            new GarageRoadConnection(2, 3, 3),
            new GarageRoadConnection(3, 4, 4)
        };

        private static RoadGraph Graph(params RoadSegment[] segments) =>
            RoadGraph.Create(new[] { new RoadNode(1), new RoadNode(2), new RoadNode(3), new RoadNode(4) }, segments).Value;

        private static GarageConfiguration Config(int id, int capacity, GarageState state,
            CarColor? assignedColor, params Car[] cars) =>
            new GarageConfiguration(id, capacity, state, assignedColor, cars);

        private static BoardState CreateBoard(params GarageConfiguration[] configurations) =>
            CreateBoardWithNetwork(configurations, Network());

        private static BoardState CreateBoardWithNetwork(GarageConfiguration[] configurations, RoadNetwork network)
        {
            var result = BoardState.Create(configurations, network);
            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? string.Empty : result.Error.Message);
            return result.Value;
        }

        private static List<int> CollectCarIds(BoardState board)
        {
            var ids = new List<int>();
            foreach (var garage in board.GetGarages())
                foreach (var car in garage.Cars)
                    ids.Add(car.Id);
            if (board.ActiveTransfer != null) ids.Add(board.ActiveTransfer.Car.Id);
            ids.Sort();
            return ids;
        }

        private static void AssertOwnership(BoardState board, List<int> expectedIds)
        {
            var actualIds = CollectCarIds(board);
            Assert.That(actualIds, Is.EqualTo(expectedIds));
            foreach (var garage in board.GetGarages())
            {
                var reserved = board.GetReservedCapacity(garage.GarageId).Value;
                Assert.That(garage.Cars.Count + reserved, Is.LessThanOrEqualTo(garage.Capacity));
            }
        }

        private static void AssertFailure<T>(DomainResult<T> result, DomainErrorCode expectedCode)
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(expectedCode));
            Assert.That(result.Error.Message, Is.Not.Empty);
        }

        private static void AssertGaragesEqual(IReadOnlyList<GarageSnapshot> expected,
            IReadOnlyList<GarageSnapshot> actual)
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
