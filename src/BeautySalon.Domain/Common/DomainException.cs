namespace BeautySalon.Domain.Common;

/// <summary>Thrown when a business rule is violated. Mapped to HTTP 400 / 409 by the API.</summary>
public class DomainException : Exception
{
    public DomainException() { }

    public DomainException(string message) : base(message) { }

    public DomainException(string message, Exception innerException) : base(message, innerException) { }

    public DomainException(string code, string message) : base(message) => Code = code;

    /// <summary>Stable, machine-readable error code (e.g. <c>service.name_required</c>).</summary>
    public string Code { get; } = "domain_error";
}
