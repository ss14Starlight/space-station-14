using Content.Client.Decals;
using Content.Client.Decals.Overlays;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Decals;
using Content.Shared.Interaction;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;

namespace Content.Client._Starlight.Crayon.Overlays;

public sealed partial class CrayonDecalGhostOverlay : DecalPlacementOverlay
{
    [Dependency] private IEyeManager _eyeManager = default!;
    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private RemoteControlInterface _remoteControl = default!;
    private readonly SharedInteractionSystem _interaction;
    private readonly DecalPrototype? _decalPrototype;
    private readonly Angle _rotation;
    private readonly Color _color;

    public CrayonDecalGhostOverlay(DecalPlacementSystem placement, SharedTransformSystem transform, SpriteSystem sprite, SharedInteractionSystem interaction, DecalPrototype? decalPrototype, Angle rotation, Color color) : base(placement, transform, sprite)
    {
        IoCManager.InjectDependencies(this);
        _interaction = interaction;
        _decalPrototype = decalPrototype;
        _rotation = rotation;
        _color = color;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (_playerManager.LocalEntity is not { } player
            || !_remoteControl.TryGetViewportEntity(args, out var viewer)
            || viewer != player)
        {
            return false;
        }

        var mouseScreenPos = _inputManager.MouseScreenPosition;
        var mousePos = _eyeManager.PixelToMap(mouseScreenPos);

        if (mousePos.MapId != args.MapId)
            return false;

        return _interaction.InRangeUnobstructed(player, mousePos);
    }

    protected override void LoadDecal()
    {
        decal = _decalPrototype;
        snap = false;
        rotation = _rotation;
        color = _color;
    }
}
