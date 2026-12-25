using System;
using System.Collections.Generic;
using GarageSort.Domain;

namespace GarageSort.Application
{
    /// <summary>Supplies a fresh, validated board for a level.</summary>
    public interface IGameplayLevel
    {
        DomainResult<BoardState> BuildRuntimeBoard();
    }

    /// <summary>Coordinates commands and explicit simulation ticks for one level.</summary>
    public sealed class GameplaySession
    {
        private BoardState _board;

        private GameplaySession(BoardState board) { _board = board; }

        public static DomainResult<GameplaySession> Create(IGameplayLevel level)
        {
            if (level == null)
                return DomainResult<GameplaySession>.Failure(DomainErrorCode.InvalidConfiguration, "A level is required.");
            var board = level.BuildRuntimeBoard();
            return board.IsSuccess
                ? DomainResult<GameplaySession>.Success(new GameplaySession(board.Value))
                : DomainResult<GameplaySession>.Failure(board.Error.Code, board.Error.Message);
        }

        public long TrafficTick => _board.TrafficTick;
        public bool IsWon => _board.IsWon;
        public InitialStateSnapshot InitialSnapshot => _board.InitialSnapshot;
        public IReadOnlyList<GarageSnapshot> GetGarages() => _board.GetGarages();
        public DomainResult<GarageSnapshot> GetGarage(int id) => _board.GetGarage(id);
        public IReadOnlyList<TrafficSnapshot> GetTrafficCars() => _board.GetTrafficCars();
        public int GetReservationCount(int id) => _board.GetReservationCount(id);
        public DomainResult<bool> IsTrafficGateOpen(int id) => _board.IsTrafficGateOpen(id);
        public DomainResult<BatchReleaseResult> TapGarage(int id) => _board.ReleaseBatch(id);

        /// <summary>Advance an exact number of logical ticks. Zero is a no-op.</summary>
        public DomainResult AdvanceTicks(int count)
        {
            if (count < 0)
                return DomainResult.Failure(DomainErrorCode.InvalidConfiguration, "Tick count cannot be negative.");
            for (int i = 0; i < count; i++)
            {
                var result = _board.AdvanceTrafficTick();
                if (!result.IsSuccess) return result;
            }
            return DomainResult.Success();
        }

        public void Restart() => _board = _board.Restart();
    }
}
