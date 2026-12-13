namespace BlazorApp.Contracts
{
    // Why an operation failed, so each caller can react properly
    // (pages show the message; the REST API maps it to 400, 404 or 409).
    public enum ServiceErrorKind
    {
        None,
        Validation,
        NotFound,
        Conflict
    }

    // Outcome of an operation that can fail for an expected reason (validation, not found, duplicate),
    // so callers can show the message instead of catching exceptions.
    public record ServiceResult(bool Succeeded, string? Error, ServiceErrorKind ErrorKind = ServiceErrorKind.None)
    {
        public static ServiceResult Success() => new(true, null);
        public static ServiceResult Failure(string error, ServiceErrorKind kind = ServiceErrorKind.Validation) => new(false, error, kind);
    }

    public record ServiceResult<T>(bool Succeeded, T? Value, string? Error, ServiceErrorKind ErrorKind = ServiceErrorKind.None)
    {
        public static ServiceResult<T> Success(T value) => new(true, value, null);
        public static ServiceResult<T> Failure(string error, ServiceErrorKind kind = ServiceErrorKind.Validation) => new(false, default, error, kind);
    }
}
