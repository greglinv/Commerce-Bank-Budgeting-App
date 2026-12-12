namespace BlazorApp.Contracts
{
    // Outcome of an operation that can fail for an expected reason (validation, not found, duplicate),
    // so callers can show the message instead of catching exceptions.
    public record ServiceResult(bool Succeeded, string? Error)
    {
        public static ServiceResult Success() => new(true, null);
        public static ServiceResult Failure(string error) => new(false, error);
    }

    public record ServiceResult<T>(bool Succeeded, T? Value, string? Error)
    {
        public static ServiceResult<T> Success(T value) => new(true, value, null);
        public static ServiceResult<T> Failure(string error) => new(false, default, error);
    }
}
