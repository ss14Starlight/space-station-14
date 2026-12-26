// ReSharper disable once CheckNamespace
namespace Content.Shared.Chemistry.Components;

public sealed partial class SolutionRegenerationComponent
{
    /// <summary>
    /// How long an EMP pauses regeneration.
    /// </summary>
    [DataField]
    public TimeSpan EmpRegenPause;
}
