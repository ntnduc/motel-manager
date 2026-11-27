namespace HomeTour.Application.Abstractions;

/// <summary>
/// Generates the next contract/invoice code for a property. Must be called inside the caller's
/// transaction (it locks the sequence row FOR UPDATE and only stages changes; the caller saves and commits).
/// </summary>
public interface ICodeGenerator
{
    /// <param name="code">CONTRACT or INVOICE.</param>
    Task<string> NextAsync(string code, Guid propertyId, CancellationToken ct = default);
}
