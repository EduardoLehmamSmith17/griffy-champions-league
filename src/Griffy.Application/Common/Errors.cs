namespace Griffy.Application.Common;

public sealed class NotFoundException(string message) : Exception(message);

/// <summary>Request conflicts with existing data (duplicates, deleting something in use).</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>An external service the action depends on did not answer (e.g. the inbox Worker is off).</summary>
public sealed class UnavailableException(string message) : Exception(message);
