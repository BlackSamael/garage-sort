using System;
using System.Collections.Generic;
using GarageSort.Domain;
using UnityEngine;

namespace GarageSort.Data
{
    [Serializable]
    public sealed class LevelTrafficSegmentData
    {
        [SerializeField] private int _segmentId;
        [SerializeField] private int _length;
        [SerializeField] private int _capacity;
        [SerializeField] private int _incomingPriority;
        public int SegmentId => _segmentId;
        public int Length => _length;
        internal TrafficSegmentSettings ToRuntime() =>
            new TrafficSegmentSettings(_segmentId, _length, _capacity, _incomingPriority);
    }

    [Serializable]
    public sealed class LevelTrafficSettings
    {
        [SerializeField] private LevelTrafficSegmentData[] _segments = Array.Empty<LevelTrafficSegmentData>();
        [SerializeField] private int _headway;
        [SerializeField] private int _endClearance;
        [SerializeField] private int _unitsPerTick;
        [SerializeField] private int _junctionZone;
        [SerializeField] private int _junctionCapacity;
        [SerializeField] private int _garageEntryCapacity;
        [SerializeField] private int _gateHoldingCapacity;

        public IReadOnlyList<LevelTrafficSegmentData> Segments => Array.AsReadOnly(_segments ?? Array.Empty<LevelTrafficSegmentData>());
        public int EndClearance => _endClearance;
        public int Headway => _headway;
        internal TrafficConfiguration ToRuntime()
        {
            var segments = new List<TrafficSegmentSettings>();
            if (_segments != null)
                foreach (var segment in _segments) segments.Add(segment == null ? null : segment.ToRuntime());
            return new TrafficConfiguration(segments, _headway, _endClearance, _unitsPerTick,
                _junctionZone, _junctionCapacity, _garageEntryCapacity, _gateHoldingCapacity);
        }
    }

    [Serializable]
    public sealed class LevelGarageEncounterData
    {
        [SerializeField] private int _nodeIndex;
        [SerializeField] private int _garageId;
        public int NodeIndex => _nodeIndex;
        public int GarageId => _garageId;
        internal GarageEncounter ToRuntime() => new GarageEncounter(_nodeIndex, _garageId);
    }

    [Serializable]
    public sealed class LevelCirculationData
    {
        [SerializeField] private int _sourceGarageId;
        [SerializeField] private int[] _segmentIds = Array.Empty<int>();
        [SerializeField] private LevelGarageEncounterData[] _encounters = Array.Empty<LevelGarageEncounterData>();
        public int SourceGarageId => _sourceGarageId;
        public IReadOnlyList<int> SegmentIds => Array.AsReadOnly(_segmentIds ?? Array.Empty<int>());
        public IReadOnlyList<LevelGarageEncounterData> Encounters =>
            Array.AsReadOnly(_encounters ?? Array.Empty<LevelGarageEncounterData>());

        internal CirculationItinerary ToRuntime()
        {
            if (_encounters == null || _segmentIds == null) return null;
            var encounters = new List<GarageEncounter>();
            foreach (var encounter in _encounters)
                encounters.Add(encounter == null ? null : encounter.ToRuntime());
            return new CirculationItinerary(_sourceGarageId, _segmentIds, encounters);
        }
    }

    [Serializable]
    public sealed class LevelWinningTap
    {
        [SerializeField] private int _garageId;
        [SerializeField] private int _ticksAfterTap;
        public int GarageId => _garageId;
        public int TicksAfterTap => _ticksAfterTap;
    }

    public sealed partial class LevelDefinition
    {
        [SerializeField] private LevelTrafficSettings _traffic;
        [SerializeField] private LevelCirculationData[] _circulation = Array.Empty<LevelCirculationData>();
        [SerializeField] private LevelWinningTap[] _winningTaps = Array.Empty<LevelWinningTap>();

        public LevelTrafficSettings Traffic => _traffic;

        public IReadOnlyList<LevelCirculationData> Circulation =>
            Array.AsReadOnly(_circulation ?? Array.Empty<LevelCirculationData>());
        public IReadOnlyList<LevelWinningTap> WinningTaps =>
            Array.AsReadOnly(_winningTaps ?? Array.Empty<LevelWinningTap>());

        private DomainResult<BoardState> BuildTrafficBoard(List<GarageConfiguration> garages, RoadNetwork roads)
        {
            if (_traffic == null || _circulation == null || _winningTaps == null || _winningTaps.Length == 0)
                return Invalid(DomainErrorCode.InvalidTrafficConfiguration,
                    $"Level {LevelId} requires traffic settings, circulation loops and a winning tap sequence.");
            var ids = new HashSet<int>();
            foreach (var garage in garages) ids.Add(garage.GarageId);
            foreach (var tap in _winningTaps)
                if (tap == null || !ids.Contains(tap.GarageId) || tap.TicksAfterTap <= 0)
                    return Invalid(DomainErrorCode.InvalidTrafficConfiguration, $"Level {LevelId} has an invalid winning tap.");
            var loops = new List<CirculationItinerary>(_circulation.Length);
            foreach (var loop in _circulation) loops.Add(loop == null ? null : loop.ToRuntime());
            return BoardState.CreateWithTraffic(garages, roads, _traffic.ToRuntime(), loops);
        }
    }
}
