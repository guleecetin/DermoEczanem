namespace Shop.Domain.Common;

/// <summary>
/// İş kuralı ihlal edildiğinde fırlatılır (ör. fiyat 0, ilaç girilmeye çalışıldı).
/// API katmanında bunu yakalayıp 400 Bad Request döneceğiz.
/// </summary>
public sealed class DomainException(string message) : Exception(message);
