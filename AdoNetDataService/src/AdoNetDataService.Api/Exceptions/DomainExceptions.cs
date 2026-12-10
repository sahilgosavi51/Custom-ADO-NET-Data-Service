namespace AdoNetDataService.Api.Exceptions;

public sealed class NotFoundException(string message) : Exception(message);

public sealed class DuplicateResourceException(string message) : Exception(message);

public sealed class InsufficientStockException(string message) : Exception(message);

public sealed class ResourceConflictException(string message) : Exception(message);
