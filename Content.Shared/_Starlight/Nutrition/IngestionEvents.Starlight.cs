// ReSharper disable once CheckNamespace
namespace Content.Shared.Nutrition;

public readonly partial record struct FullyEatenEvent
{
    /// <summary>
    /// The recipient of the food, which can differ from the user when force-fed.
    /// </summary>
    public EntityUid Eater { get; init; } = User;
}
