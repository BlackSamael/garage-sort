using GarageSort.Domain;

namespace GarageSort.Application
{
    /// <summary>Exposes player-triggered garage release commands without choosing destinations.</summary>
    public sealed class GarageReleaseService
    {
        private BoardState _board;

        public GarageReleaseService(BoardState board)
        {
            _board = board ?? throw new System.ArgumentNullException(nameof(board));
        }

        public BoardState Board => _board;

        public DomainResult<BatchReleaseResult> ReleaseBatch(int garageId) => _board.ReleaseBatch(garageId);

        public BoardState Restart()
        {
            _board = _board.Restart();
            return _board;
        }
    }
}
