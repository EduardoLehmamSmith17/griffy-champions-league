namespace Griffy.Application.Common;

public sealed class NotFoundException(string message) : Exception(message);

/// <summary>Request conflicts with existing data (duplicates, deleting something in use).</summary>
public sealed class ConflictException(string message) : Exception(message);
