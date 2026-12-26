using System.Numerics;
using Content.Client.Hands.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Content.Shared._Starlight.CombatMode;
using Robust.Shared.Utility;
using Content.Shared._Starlight.Weapons.Ranged.Components;
using Robust.Shared.Prototypes;
using SixLabors.ImageSharp.PixelFormats;
using Robust.Shared.Graphics.RSI;
using Content.Client.Weapons.Ranged.Systems;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Client._Starlight.Mechs;
using Content.Client._Starlight.Weapons.Ranged;

namespace Content.Client.CombatMode;

/// <summary>
///   This shows something like crosshairs for the combat mode next to the mouse cursor.
///   For weapons with the gun class, a crosshair of one type is displayed,
///   while for all other types of weapons and items in hand, as well as for an empty hand,
///   a crosshair of a different type is displayed. These crosshairs simply show the state of combat mode (on|off).
/// </summary>
public sealed class CombatModeIndicatorsOverlay : Overlay
{
    private readonly IInputManager _inputManager;
    private readonly IEntityManager _entMan;
    private readonly IEyeManager _eye;
    private readonly CombatModeSystem _combat;
    private readonly HandsSystem _hands = default!;

    #region Starlight
    private readonly RemoteControlInterface _remoteControl;
    private readonly MechSystem _mech;
    private readonly IClyde _clyde = default!;
    private readonly SightPrototype? _gunSight;
    private readonly SightPrototype? _gunBoltSight;
    private readonly SightPrototype? _meleeSight;
    private readonly float? _scale;
    private readonly float? _offset;
    private readonly Color? _main;
    private readonly Color? _second;
    private readonly bool _rangedRotation = true;
    private readonly bool _meleeRotation = true;
    private readonly bool _showBoltIndicator = true;
    private readonly bool _showJamIndicator = true;
    private readonly bool _showHeatIndicator = true;
    private Texture? _boltIndicator;
    private Texture? _jamIndicator;
    private static readonly ResPath IndicatorRsi = new("/Textures/_Starlight/Interface/Misc/sight_indicators.rsi");
    private static readonly Color BoltIndicatorColor = Color.FromHex("#ffd34d").WithAlpha(0.9f);
    private static readonly Color JamIndicatorColor = Color.FromHex("#ff4d4d").WithAlpha(0.9f);
    private ICursor? _blankCursor;
    private Control? _hiddenCursorViewport;
    #endregion

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public CombatModeIndicatorsOverlay(IInputManager input, IEntityManager entMan, IPrototypeManager prototypes,
            IEyeManager eye, CombatModeSystem combatSys, HandsSystem hands, IClyde clyde, SightPrototype gunSight, SightPrototype meleeSight, float scale, float offset, Color main, Color second, bool rangedRotation = true, bool meleeRotation = true, bool showBoltIndicator = true, bool showJamIndicator = true, bool showHeatIndicator = true) // Starlight-edit
    {
        _inputManager = input;
        _entMan = entMan;
        _eye = eye;
        _combat = combatSys;
        _hands = hands;
        _remoteControl = entMan.System<RemoteControlInterface>(); // Starlight
        _mech = entMan.System<MechSystem>(); // Starlight
        // Starlight-start: replace Texture to Proto
        _gunSight = gunSight;
        _meleeSight = meleeSight;
        _clyde = clyde;
        _scale = scale;
        _offset = offset;
        _main = main;
        _second = second;
        _rangedRotation = rangedRotation;
        _meleeRotation = meleeRotation;
        _showBoltIndicator = showBoltIndicator;
        _showJamIndicator = showJamIndicator;
        _showHeatIndicator = showHeatIndicator;

        if (_gunSight.BoltVariant != null)
            prototypes.TryIndex(_gunSight.BoltVariant, out _gunBoltSight);
        // Starlight-end
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var mouseScreenPosition = _inputManager.MouseScreenPosition;
        var eye = _remoteControl.ControlledEye ?? _eye.CurrentEye; // Starlight
        var mousePosMap = _remoteControl.RemoteMousePosition ?? _eye.PixelToMap(mouseScreenPosition); // Starlight
        if (mousePosMap.MapId != args.MapId)
            return;

        var handEntity = _remoteControl.ControlledEntity ?? _mech.GetPilotWeapon() ?? _hands.GetActiveHandEntity(); // Starlight
        var isHandGunItem = _entMan.TryGetComponent<GunComponent>(handEntity, out var gun); // Starlight-edit
        var isGunBolted = true;
        if (_entMan.TryGetComponent(handEntity, out ChamberMagazineAmmoProviderComponent? chamber))
            isGunBolted = chamber.BoltClosed ?? true;

        var remoteViewport = _remoteControl.ControlledViewport; // Starlight
        var mousePos = remoteViewport?.WorldToScreen(mousePosMap.Position) ?? mouseScreenPosition.Position; // Starlight
        var uiScale = (args.ViewportControl as Control)?.UIScale ?? 1f;
        var limitedScale = uiScale > 1.25f ? 1.25f : uiScale;

        // Starlight-start

        var spriteSys = _entMan.EntitySysManager.GetEntitySystem<SpriteSystem>();

        var showOpenBolt = isHandGunItem && !isGunBolted && _showBoltIndicator;
        var sight = isHandGunItem ? (!showOpenBolt || _gunBoltSight == null ? _gunSight : _gunBoltSight) : _meleeSight;
        if (sight == null)
            return;

        UpdateCursor(args.ViewportControl as Control, !sight.ShowCursor);

        var scale = limitedScale * Math.Clamp(_scale ?? 0.6f, 0f, 1f);

        // Spread originates from the shooter, not from the (possibly offset) eye.
        var originMap = handEntity != null
            ? _entMan.System<SharedTransformSystem>().GetMapCoordinates(handEntity.Value)
            : eye.Position; // Starlight
        var originScreen = remoteViewport?.WorldToScreen(originMap.Position) ?? _eye.MapToScreen(originMap).Position; // Starlight
        var rot = MathF.Atan2(originScreen.Y - mousePos.Y, originScreen.X - mousePos.X);
        rot -= MathF.PI / 2f;
        var rsiState = spriteSys.RsiStateLike(sight.Sprite);
        if (rsiState.IsAnimated && rsiState.AnimationFrameCount >= 3)
        {

            var currentAngle = 0f;
            if (isHandGunItem && handEntity != null)
                currentAngle = (float)_entMan.System<GunSystem>().PeekSpread(handEntity.Value).Degrees;

            var bracket1 = rsiState.GetFrame(RsiDirection.South, 0); // Left
            var sightTexture = rsiState.GetFrame(RsiDirection.South, 1); // Center
            var bracket2 = rsiState.GetFrame(RsiDirection.South, 2); // Right

            Texture? bracket3 = null; // Down
            Texture? bracket4 = null; // Up

            if (rsiState.AnimationFrameCount >= 4)
                bracket3 = rsiState.GetFrame(RsiDirection.South, 3);

            if (rsiState.AnimationFrameCount >= 5)
                bracket4 = rsiState.GetFrame(RsiDirection.South, 4);

            var offset = CalculateOffset(currentAngle, (originScreen - mousePos).Length());
            DrawSightPartial(sightTexture, bracket1, bracket2, args.ScreenHandle, rot, mousePos, scale,_main ?? sight.MainColor,_second ?? sight.StrokeColor, offset, isHandGunItem ? _rangedRotation : _meleeRotation, bracket3, bracket4);
        }
        else
        {
            var sightTexture = spriteSys.Frame0(sight.Sprite);
            DrawOverlayPart(sightTexture, args.ScreenHandle, mousePos, scale, _main ?? sight.MainColor, _second ?? sight.StrokeColor);
        }

        if (isHandGunItem && handEntity != null)
        {
            var indicatorsPos = mousePos + (new Vector2(14f, 12f) * limitedScale);
            if (_showHeatIndicator)
                indicatorsPos.Y += DrawHeatGauge(args.ScreenHandle, handEntity.Value, indicatorsPos, limitedScale);

            DrawStatusIndicators(args.ScreenHandle, spriteSys, indicatorsPos, limitedScale, showOpenBolt, _showJamIndicator && IsJammed(handEntity.Value));
        }

        // Starlight-end
    }

    #region Starlight
    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // Starlight-start
        if (_remoteControl.ControlledEntity is not null)
        {
            if (!_combat.IsInCombatMode()
                || args.ViewportControl != _remoteControl.ControlledViewport
                || _remoteControl.RemoteMousePosition is null)
            {
                UpdateCursor(null, false);
                return false;
            }

            return base.BeforeDraw(in args);
        }
        // Starlight-end

        if (!_combat.IsInCombatMode())
        {
            UpdateCursor(null, false);
            return false;
        }

        return base.BeforeDraw(in args);
    }

    private bool IsJammed(EntityUid gun)
        => (_entMan.TryGetComponent<GunHeatComponent>(gun, out var heat) && heat.Jammed)
        || (_entMan.TryGetComponent<GunJamDefectComponent>(gun, out var defect) && defect.IsJammed);

    private float DrawHeatGauge(DrawingHandleScreen screen, EntityUid gun, Vector2 position, float uiScale)
    {
        if (!_entMan.TryGetComponent<GunHeatComponent>(gun, out var heat))
            return 0f;

        var (fill, jam) = GunHeatStatusControl.GetFractions(heat);
        if (fill <= 0.01f)
            return 0f;

        screen.SetTransform(Matrix3x2.Identity);

        var size = new Vector2(30f, 5f) * uiScale;
        GunHeatStatusControl.DrawGauge(screen, UIBox2.FromDimensions(position, size), fill, jam, MathF.Max(1f, uiScale));
        return size.Y + (3f * uiScale);
    }

    private void DrawStatusIndicators(DrawingHandleScreen screen, SpriteSystem sprites, Vector2 position, float uiScale, bool boltOpen, bool jammed)
    {
        if (!boltOpen && !jammed)
            return;

        _boltIndicator ??= sprites.Frame0(new SpriteSpecifier.Rsi(IndicatorRsi, "bolt_open"));
        _jamIndicator ??= sprites.Frame0(new SpriteSpecifier.Rsi(IndicatorRsi, "jammed"));

        screen.SetTransform(Matrix3x2.Identity);

        var size = _boltIndicator.Size * 1.5f * uiScale;

        if (jammed)
        {
            screen.DrawTextureRect(_jamIndicator, UIBox2.FromDimensions(position, size), JamIndicatorColor);
            position.X += size.X + (2f * uiScale);
        }

        if (boltOpen)
            screen.DrawTextureRect(_boltIndicator, UIBox2.FromDimensions(position, size), BoltIndicatorColor);
    }

    private void UpdateCursor(Control? viewport, bool hidden)
    {
        var target = hidden ? viewport : null;
        if (_hiddenCursorViewport == target)
            return;

        _hiddenCursorViewport?.CustomCursorShape = null;

        _hiddenCursorViewport = target;
        if (target == null)
            return;

        _blankCursor ??= _clyde.CreateCursor(new SixLabors.ImageSharp.Image<Rgba32>(32, 32), Vector2i.Zero);
        target.CustomCursorShape = _blankCursor;
    }

    protected override void DisposeBehavior()
    {
        UpdateCursor(null, false);
        _blankCursor?.Dispose();
        base.DisposeBehavior();
    }

    private float CalculateOffset(float spreadDegrees, float distance)
    {
        // Shots deviate up to half of the spread cone to either side.
        var halfAngleRad = spreadDegrees * 0.5f * MathF.PI / 180f;
        var offset = MathF.Tan(halfAngleRad) * distance;
        // So if slider is in center: 0.5 + 0.5 = 1, meaning no change. If slider is at minimum: 0 + 0.5 = 0.5, meaning offset is halved. If slider is at maximum: 1 + 0.5 = 1.5, meaning offset is increased by 50%.
        offset *= (_offset ?? 0.5f) + 0.5f;
        return offset;
    }

    private void DrawSightPartial(Texture sight, Texture bracket1, Texture bracket2, DrawingHandleScreen screen, float rotation, Vector2 centerPos, float scale, Color mainColor, Color strokeColor, float offset, bool rotate, Texture? bracket3 = null, Texture? bracket4 = null)
    {
        DrawOverlayPart(sight, screen, centerPos, scale, mainColor, strokeColor);

        var bracketSize1 = bracket1.Size * scale;
        var bracketSize2 = bracket2.Size * scale;

        if (rotate)
            screen.SetTransform(Matrix3x2.CreateRotation(rotation, centerPos));

        var bracket1Pos = centerPos + new Vector2(-offset - (bracketSize1.X * 0.5f), 0f);
        var bracket2Pos = centerPos + new Vector2(offset + (bracketSize2.X * 0.5f), 0f);
        DrawOverlayPart(bracket1, screen, bracket1Pos, scale, mainColor, strokeColor);
        DrawOverlayPart(bracket2, screen, bracket2Pos, scale, mainColor, strokeColor);

        if (bracket3 != null)
        {
            var bracket3Pos = centerPos + new Vector2(0f, offset + (bracketSize1.Y * 0.5f));
            DrawOverlayPart(bracket3, screen, bracket3Pos, scale, mainColor, strokeColor);
        }

        if (bracket4 != null)
        {
            var bracket4Pos = centerPos + new Vector2(0f, -offset - (bracketSize2.Y * 0.5f));
            DrawOverlayPart(bracket4, screen, bracket4Pos, scale, mainColor, strokeColor);
        }
    }

    private static void DrawOverlayPart(Texture texture, DrawingHandleScreen screen, Vector2 position, float scale, Color mainColor, Color strokeColor)
    {
        var size = texture.Size * scale;
        screen.DrawTextureRect(texture,
            UIBox2.FromDimensions(position - (size * 0.5f), size), strokeColor);
        screen.DrawTextureRect(texture,
            UIBox2.FromDimensions(position - (size * 0.5f) - new Vector2(3f, 3f), size + new Vector2(7f, 7f)), mainColor);
    }

    #endregion
}
