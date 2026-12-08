namespace LeaveManagement.Api.Domain;

/// <summary>Base type for business rule failures; mapped to HTTP problem details.</summary>
public abstract class DomainException(string message) : Exception(message);

public sealed class NotFoundException(string message) : DomainException(message);

public sealed class ConflictException(string message) : DomainException(message);

public sealed class ForbiddenException(string message) : DomainException(message);

public sealed class ValidationException(string message) : DomainException(message);
