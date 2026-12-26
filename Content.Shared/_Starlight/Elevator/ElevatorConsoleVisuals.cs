using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Elevator;

[Serializable, NetSerializable]
public enum ElevatorConsoleVisuals : byte
{
    State
}

[Serializable, NetSerializable]
public enum ElevatorConsoleLayers : byte
{
    Screen
}

[Serializable, NetSerializable]
public enum ElevatorConsoleState : byte
{
    Idle,
    Up,
    Down
}
