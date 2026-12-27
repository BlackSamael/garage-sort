using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Immutable result of one successful atomic garage batch release.</summary>
    public sealed class BatchReleaseResult
    {
        private readonly ReadOnlyCollection<StagedCarSnapshot> _cars;

        internal BatchReleaseResult(int sourceGarageId, long batchId,
            IEnumerable<StagedCarSnapshot> cars)
        {
            SourceGarageId = sourceGarageId;
            BatchId = batchId;
            var copies = new List<StagedCarSnapshot>();
            foreach (var car in cars)
                copies.Add(new StagedCarSnapshot(car.Car, car.SourceGarageId, car.BatchId,
                    car.BatchOrder, car.ReleaseSequence));
            _cars = copies.AsReadOnly();
        }

        public int SourceGarageId { get; }
        public long BatchId { get; }
        /// <summary>Released cars in their original exit-to-back order.</summary>
        public IReadOnlyList<StagedCarSnapshot> Cars => _cars;
    }
}
