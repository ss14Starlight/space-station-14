namespace Content.Server._Starlight.GameTicking.Rules.Components;

/// <summary>
/// Game rule for blood bound. Handles conversion.
/// </summary>
[RegisterComponent, Access(typeof(BloodBoundRuleSystem))]
public sealed partial class BloodBoundRuleComponent : Component
{
    public static readonly TimeSpan DefaultConvertibleUpdateInterval = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Time between checks for crew who can be recruited.
    /// </summary>
    [DataField]
    public TimeSpan ConvertibleUpdateInterval = DefaultConvertibleUpdateInterval;
}
