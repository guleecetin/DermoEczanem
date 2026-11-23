namespace Shop.Application.Common;

/// <summary>Aranan kayıt yok → API 404 döner.</summary>
public sealed class NotFoundException(string message) : Exception(message);

/// <summary>Kayıt çakışıyor (ör. aynı isimde marka var) → API 409 döner.</summary>
public sealed class ConflictException(string message) : Exception(message);
