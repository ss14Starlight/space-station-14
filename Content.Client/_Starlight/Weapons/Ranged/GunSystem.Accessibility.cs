using Content.Client._Starlight.Accessibility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;
}
