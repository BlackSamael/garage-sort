using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GarageSort.Domain
{
    /// <summary>Immutable snapshot of all garages at the start of a board session.</summary>
    public sealed class InitialStateSnapshot
    {
        private readonly ReadOnlyCollection<GarageSnapshot> _garages;

        internal InitialStateSnapshot(IEnumerable<GarageSnapshot> garages)
        {
            var copies = new List<GarageSnapshot>();
            foreach (var garage in garages)
            {
                copies.Add(new GarageSnapshot(
                    garage.GarageId,
                    garage.Capacity,
                    garage.ReleaseStagingCapacity,
                    garage.State,
                    garage.AssignedColor,
                    garage.Cars));
            }

            _garages = copies.AsReadOnly();
        }

        /// <summary>Garage snapshots in the original configuration order.</summary>
        public IReadOnlyList<GarageSnapshot> Garages => _garages;
    }
}
