namespace Aj.Api.Core.Error;

/// <summary>Konflikt reguły biznesowej → 409. Odpowiednik Javowego BusinessConflictException.</summary>
public class BusinessConflictException(string message) : Exception(message);
