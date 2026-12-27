namespace Content.Server._Starlight.Bed.Cryostorage;

/// <summary>
/// Raised when a body is moved into cryostorage.
/// </summary>
/// <param name="CanRejoin">Whether its player retains the mind and can return from storage.</param>
[ByRefEvent]
public readonly record struct CryoStoredEvent(bool CanRejoin = false);
