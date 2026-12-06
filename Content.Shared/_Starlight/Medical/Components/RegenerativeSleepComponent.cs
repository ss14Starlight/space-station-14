using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

// ReSharper disable CheckNamespace
namespace Content.Shared._Starlight.Medical.Components;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class RegenerativeSleepComponent : Component
{
    /// <summary>
    /// Time between healing updates, in seconds.
    /// </summary>
    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The next absolute game-time timestamp when healing may occur.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan NextHeal;

    /// <summary>
    /// Positive damage amounts to heal per update; the system negates these values when applying them.
    /// </summary>
    [DataField]
    public DamageSpecifier HealingPerUpdate = new();

    /// <summary>
    /// Positive bleed amount to heal per update; the system negates this value when applying it.
    /// </summary>
    [DataField]
    public float BleedHealPerUpdate = 0.5f;

    /// <summary>
    /// Minimum time between purrs when regenerative sleeping is active.
    /// </summary>
    [DataField]
    public TimeSpan MinPurrInterval = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Maximum time between purrs when regenerative sleeping is active.
    /// </summary>
    [DataField]
    public TimeSpan MaxPurrInterval = TimeSpan.FromSeconds(8);

    /// <summary>
    /// The next absolute game-time timestamp when a purr may play.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan NextPurr;

    /// <summary>
    /// Sound played on a healing purr.
    /// </summary>
    [DataField]
    public SoundSpecifier PurrSound = new SoundCollectionSpecifier("FelionoidPurrs");

    /// <summary>
    /// Popup shown when purring during regenerative sleep.
    /// </summary>
    [DataField]
    public LocId PurrPopup = "regenerative-sleep-purring";

    /// <summary>
    /// Stashed snore sound and popup. Snoring is suppressed while regenerative sleep is active and restored after.
    /// </summary>
    public (LocId? Popup, SoundSpecifier? Sound)? StashedSnore;
}
