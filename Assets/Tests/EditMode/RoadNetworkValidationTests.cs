using NUnit.Framework;

namespace GarageSort.Domain.Tests
{
    public sealed class RoadNetworkValidationTests
    {
        [Test]
        public void RoadGraphRejectsDuplicateNodeIdsAndMissingSegmentEndpoints()
        {
            AssertFailure(RoadGraph.Create(new[] { new RoadNode(1), new RoadNode(1) },
                new RoadSegment[0]), DomainErrorCode.InvalidRoadConfiguration);
            AssertFailure(RoadGraph.Create(new[] { new RoadNode(1) },
                new[] { new RoadSegment(10, 1, 2) }), DomainErrorCode.InvalidRoadConfiguration);
        }

        [Test]
        public void RoadNetworkRejectsMissingRouteReferences()
        {
            var graph = Graph(new RoadSegment(11, 1, 2));
            AssertFailure(RoadNetwork.Create(graph, Connections(),
                new[] { new FixedRoute(1, 2, new[] { 1, 99 }, new[] { 11 }) },
                new TrafficGateConfiguration[0]), DomainErrorCode.InvalidRoute);
            AssertFailure(RoadNetwork.Create(graph, Connections(),
                new[] { new FixedRoute(1, 2, new[] { 1, 2 }, new[] { 99 }) },
                new TrafficGateConfiguration[0]), DomainErrorCode.InvalidRoute);
        }

        [Test]
        public void RoadNetworkRejectsWrongDirectedConnectivityAndGarageEndpoints()
        {
            var twoConnections = new[] { new GarageRoadConnection(1, 1, 1), new GarageRoadConnection(2, 2, 2) };
            AssertFailure(RoadNetwork.Create(Graph(new RoadSegment(11, 2, 1)), twoConnections,
                new[] { new FixedRoute(1, 2, new[] { 1, 2 }, new[] { 11 }) },
                new TrafficGateConfiguration[0]), DomainErrorCode.InvalidRoute);
            AssertFailure(RoadNetwork.Create(Graph(new RoadSegment(11, 1, 2)), Connections(),
                new[] { new FixedRoute(1, 2, new[] { 2, 3 }, new[] { 11 }) },
                new TrafficGateConfiguration[0]), DomainErrorCode.InvalidRoute);
        }

        [Test]
        public void RoadNetworkRejectsDuplicateDirectedRoutePair()
        {
            var route = new FixedRoute(1, 2, new[] { 1, 2 }, new[] { 11 });
            AssertFailure(RoadNetwork.Create(Graph(new RoadSegment(11, 1, 2)), Connections(),
                new[] { route, route }, new TrafficGateConfiguration[0]), DomainErrorCode.InvalidRoute);
        }

        [Test]
        public void FixedRouteSupportsMultipleDirectGarageNodeConnections()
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
        public void BoardCreationStillRequiresDirectGarageNodeBindings()
        {
            var graph = RoadGraph.Create(new[] { new RoadNode(1), new RoadNode(2) }, new RoadSegment[0]).Value;
            var network = RoadNetwork.Create(graph, new[] { new GarageRoadConnection(1, 1, 1) },
                new FixedRoute[0], new TrafficGateConfiguration[0]).Value;
            var board = BoardState.Create(new[]
            {
                new GarageConfiguration(1, 2, GarageState.MixedSource, null, new[] { new Car(1, CarColor.Red) }),
                new GarageConfiguration(2, 2, GarageState.Empty, null, new Car[0])
            }, network);
            AssertFailure(board, DomainErrorCode.InvalidRoadConfiguration);
        }

        private static RoadGraph Graph(params RoadSegment[] segments) =>
            RoadGraph.Create(new[] { new RoadNode(1), new RoadNode(2), new RoadNode(3) }, segments).Value;

        private static GarageRoadConnection[] Connections() => new[]
        {
            new GarageRoadConnection(1, 1, 1), new GarageRoadConnection(2, 2, 2)
        };

        private static void AssertFailure<T>(DomainResult<T> result, DomainErrorCode code)
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Message, Is.Not.Empty);
        }
    }
}
