using System;

namespace GarageSort.Domain
{
    /// <summary>Opaque operation token created by Domain for one active transfer.</summary>
    public readonly struct TransferOperationId : IEquatable<TransferOperationId>
    {
        private readonly Guid _value;

        internal TransferOperationId(Guid value)
        {
            _value = value;
        }

        public bool Equals(TransferOperationId other) => _value.Equals(other._value);
        public override bool Equals(object obj) => obj is TransferOperationId other && Equals(other);
        public override int GetHashCode() => _value.GetHashCode();
        public static bool operator ==(TransferOperationId left, TransferOperationId right) => left.Equals(right);
        public static bool operator !=(TransferOperationId left, TransferOperationId right) => !left.Equals(right);
        public override string ToString() => _value.ToString("N");
    }
}
