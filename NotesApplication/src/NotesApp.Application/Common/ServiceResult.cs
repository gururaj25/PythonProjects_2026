namespace NotesApp.Application.Common;

/// <summary>
/// Lightweight result pattern for validation/business-rule failures.
/// "Not found / not yours" is always reported as failure so the UI maps it
/// to 404 without leaking existence information (IDOR-safe).
/// </summary>
public record ServiceResult(bool Succeeded, IReadOnlyList<string> Errors)
{
    public static ServiceResult Ok() => new(true, Array.Empty<string>());
    public static ServiceResult Fail(params string[] errors) => new(false, errors);
}

public record ServiceResult<T>(bool Succeeded, IReadOnlyList<string> Errors, T? Value)
{
    public static ServiceResult<T> Ok(T value) => new(true, Array.Empty<string>(), value);
    public static ServiceResult<T> Fail(params string[] errors) => new(false, errors, default);
}
