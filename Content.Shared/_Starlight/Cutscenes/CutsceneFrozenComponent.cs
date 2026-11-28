using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Cutscenes;

/// <summary>
/// Added to player-controlled entities while a global cutscene is playing.
/// The entity can't take damage, move, act, speak, emote or use LOOC and dead chat.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CutsceneFrozenComponent : Component;
