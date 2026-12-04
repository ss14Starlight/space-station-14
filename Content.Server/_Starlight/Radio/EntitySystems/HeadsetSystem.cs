using Content.Server._Starlight.Sound;

// ReSharper disable once CheckNamespace
namespace Content.Server.Radio.EntitySystems;

public sealed partial class HeadsetSystem
{
    [Dependency] private ChatHearingSystem _chatHearing = default!;
}
