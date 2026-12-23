using GarageSort.Domain;

namespace GarageSort.Application
{
    /// <summary>Coordinates Domain transfer commands and presentation callbacks without owning cars.</summary>
    public sealed class TransferCoordinator
    {
        private BoardState _board;

        public TransferCoordinator(BoardState board)
        {
            _board = board ?? throw new System.ArgumentNullException(nameof(board));
        }

        /// <summary>The current Domain board; gameplay state remains owned by Domain.</summary>
        public BoardState Board => _board;

        /// <summary>Information needed to start a presentation animation, or null when idle.</summary>
        public TransferSnapshot ActiveTransfer => _board.ActiveTransfer;

        /// <summary>Checks transfer legality without starting a transfer or mutating Domain state.</summary>
        public DomainResult CanBeginTransfer(int sourceGarageId, int destinationGarageId) =>
            _board.CanBeginTransfer(sourceGarageId, destinationGarageId);

        public DomainResult<TransferSnapshot> BeginTransfer(int sourceGarageId, int destinationGarageId) =>
            _board.BeginTransfer(sourceGarageId, destinationGarageId);

        public DomainResult CompleteTransfer(TransferOperationId operationId) =>
            _board.CompleteTransfer(operationId);

        public DomainResult CancelTransfer(TransferOperationId operationId) =>
            _board.CancelTransfer(operationId);

        /// <summary>Replaces the session board with its exact initial state and no active transfer.</summary>
        public BoardState Restart()
        {
            _board = _board.Restart();
            return _board;
        }
    }
}
