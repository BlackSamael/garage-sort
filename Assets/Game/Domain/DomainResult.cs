using System;

namespace GarageSort.Domain
{
    /// <summary>A descriptive domain failure.</summary>
    public readonly struct DomainError
    {
        /// <summary>Creates an error with a stable code and readable message.</summary>
        public DomainError(DomainErrorCode code, string message)
        {
            Code = code;
            Message = message ?? string.Empty;
        }

        /// <summary>Stable machine-readable error code.</summary>
        public DomainErrorCode Code { get; }

        /// <summary>Readable explanation suitable for diagnostics and validation UI.</summary>
        public string Message { get; }

        internal static DomainError None => new DomainError(DomainErrorCode.None, string.Empty);
    }

    /// <summary>Result of a domain operation that does not return a value.</summary>
    public readonly struct DomainResult
    {
        private DomainResult(bool succeeded, DomainError error)
        {
            IsSuccess = succeeded;
            Error = error;
        }

        /// <summary>Whether the operation succeeded.</summary>
        public bool IsSuccess { get; }

        /// <summary>Error details when the operation failed.</summary>
        public DomainError Error { get; }

        /// <summary>Creates a successful result.</summary>
        public static DomainResult Success() => new DomainResult(true, DomainError.None);

        /// <summary>Creates a failed result.</summary>
        public static DomainResult Failure(DomainErrorCode code, string message) =>
            new DomainResult(false, new DomainError(code, message));
    }

    /// <summary>Result of a domain operation that returns a value on success.</summary>
    public readonly struct DomainResult<T>
    {
        private readonly T _value;

        private DomainResult(bool succeeded, T value, DomainError error)
        {
            IsSuccess = succeeded;
            _value = value;
            Error = error;
        }

        /// <summary>Whether the operation succeeded.</summary>
        public bool IsSuccess { get; }

        /// <summary>Error details when the operation failed.</summary>
        public DomainError Error { get; }

        /// <summary>Successful result value. Reading this after failure throws.</summary>
        public T Value
        {
            get
            {
                if (!IsSuccess)
                {
                    throw new InvalidOperationException("A failed domain result has no value.");
                }

                return _value;
            }
        }

        /// <summary>Creates a successful result with a value.</summary>
        public static DomainResult<T> Success(T value) =>
            new DomainResult<T>(true, value, DomainError.None);

        /// <summary>Creates a failed result.</summary>
        public static DomainResult<T> Failure(DomainErrorCode code, string message) =>
            new DomainResult<T>(false, default(T), new DomainError(code, message));
    }
}
