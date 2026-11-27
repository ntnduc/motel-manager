namespace HomeTour.Application.Common;

/// <summary>Implemented by update DTOs that carry the target id in the body (generic update).</summary>
public interface IHasId
{
    Guid Id { get; }
}
