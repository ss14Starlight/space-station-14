namespace Content.Shared._Starlight.CombatMode.Pacification;

/// <summary>
/// Marks an entity as a valid target for pacified entities to attack.
/// Used for environmental entities that require MobState for NPC targeting.
/// </summary>
[RegisterComponent]
public sealed partial class PacifismAllowedTargetComponent : Component;
