using System.Numerics;
using Content.Client.Resources;
using Content.Shared._Starlight.TacticalVisor;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.TacticalVisor;

public sealed partial class TacticalVisorOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEyeManager _eyes = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IResourceCache _resources = default!;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;
    public readonly Entity<TacticalVisorComponent> Visor;
    public readonly EntityUid Wearer;

    private static readonly ProtoId<ShaderPrototype> FilterShader = "TacticalVisorPhosphor";
    private static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(0.25);
    private static readonly Vector2 InstrumentSize = new(258, 106);
    private const float PanelMargin = 12f;
    private readonly TacticalVisorHudSystem _hud;
    private readonly ShaderInstance _filter;
    private readonly Font _font;
    private readonly Font _bold;
    private readonly TimeSpan _started;
    private TimeSpan _nextRead;
    private TacticalVisorReadout _readout;

    private readonly string _terminal = Loc.GetString("tactical-visor-terminal");
    private readonly string _linked = Loc.GetString("tactical-visor-terminal-linked");
    private readonly string _jammed = Loc.GetString("tactical-visor-terminal-jammed");
    private readonly string _boot = Loc.GetString("tactical-visor-boot");
    private readonly string _idLabel = Loc.GetString("tactical-visor-id");
    private readonly string _roleLabel = Loc.GetString("tactical-visor-role-label");

    private Color PanelBackground => Color.InterpolateBetween(Color.Black, Visor.Comp.PhosphorColor, 0.055f).WithAlpha(0.9f);

    /// <summary>Starts the HUD and its boot sequence for the current wearer.</summary>
    public TacticalVisorOverlay(TacticalVisorHudSystem hud, Entity<TacticalVisorComponent> visor, EntityUid wearer)
    {
        IoCManager.InjectDependencies(this);
        _hud = hud;
        Visor = visor;
        Wearer = wearer;
        _filter = _prototypes.Index(FilterShader).Instance();
        _font = _resources.GetFont("/Fonts/RobotoMono/RobotoMono-Regular.ttf", 10);
        _bold = _resources.GetFont("/Fonts/RobotoMono/RobotoMono-Bold.ttf", 11);
        _started = _timing.RealTime;
    }

    internal void RefreshReadout() => _nextRead = TimeSpan.Zero;

    protected override bool BeforeDraw(in OverlayDrawArgs args)
        => args.ViewportControl == _eyes.MainViewport && _player.LocalEntity == Wearer;

    protected override void Draw(in OverlayDrawArgs args)
    {
        var now = _timing.RealTime;
        if (now >= _nextRead)
        {
            _readout = _hud.ReadInstruments(Wearer, Visor.Owner);
            _nextRead = now + ReadInterval;
        }

        var screen = args.ScreenHandle;
        var bounds = args.ViewportBounds;
        var tint = Visor.Comp.PhosphorColor;
        if (Visor.Comp.FilterEnabled)
        {
            screen.UseShader(_filter);
            screen.DrawTextureRect(Texture.White, bounds, tint);
            screen.UseShader(null);
        }

        var uiScale = (args.ViewportControl as Control)?.UIScale ?? 1f;
        if (_readout.SquadHeader != null)
            uiScale = GetLinkedHudScale(bounds, uiScale, _readout.Squad.Length);

        var panel = GetPanelBounds(bounds, uiScale, out var scale);
        if (scale <= 0f)
            return;

        DrawSquad(args, panel, uiScale, tint);

        if (Visor.Comp.UsesFireteams)
            panel = _hud.Instruments.Place(bounds, panel, scale);

        var origin = panel.TopLeft;
        screen.DrawRect(panel, PanelBackground);
        screen.DrawRect(UIBox2.FromDimensions(origin, new Vector2(3 * scale, panel.Height)), tint);
        screen.DrawLine(origin + (new Vector2(10, 25) * scale), panel.TopRight + (new Vector2(-10, 25) * scale), tint.WithAlpha(0.35f));

        var powerWidth = screen.GetDimensions(_font, _readout.Power, scale).X;
        var terminal = _readout.Jammed ? _jammed : _readout.SquadHeader == null ? _terminal : _linked;
        var titleInset = 11 + DrawGrip(screen, origin, scale, tint);
        DrawFitted(screen, _font, origin + (new Vector2(titleInset, 5) * scale), terminal,
            panel.Width - ((titleInset + 18) * scale) - powerWidth, scale, tint);
        screen.DrawString(_font, panel.TopRight + new Vector2((-10 * scale) - powerWidth, 5 * scale), _readout.Power, scale, tint);

        var bootProgress = (float)(now - _started).TotalSeconds / 0.65f;
        if (bootProgress < 1f)
        {
            screen.DrawString(_bold, origin + (new Vector2(11, 32) * scale), _boot, scale, tint);
            var bar = UIBox2.FromDimensions(origin + (new Vector2(11, 59) * scale), new Vector2(panel.Width - (22 * scale), 3 * scale));
            screen.DrawRect(bar, tint.WithAlpha(0.2f));
            screen.DrawRect(UIBox2.FromDimensions(bar.TopLeft, new Vector2(bar.Width * bootProgress, bar.Height)), tint);
            return;
        }

        var idPos = origin + (new Vector2(11, 29) * scale);
        var labelWidth = screen.DrawString(_font, idPos, _idLabel, scale, tint).X + (8 * scale);
        var textWidth = panel.Width - (22 * scale);
        DrawFitted(screen, _bold, idPos + new Vector2(labelWidth, 0), _readout.Name,
            textWidth - labelWidth, scale, Color.White);
        DrawFitted(screen, _font, origin + (new Vector2(11, 48) * scale), _readout.Job, textWidth, scale, tint);
        var rolePos = origin + (new Vector2(11, 67) * scale);
        var roleOffset = screen.DrawString(_font, rolePos, _roleLabel, scale, tint).X + (8 * scale);
        DrawFitted(screen, _font, rolePos + new Vector2(roleOffset, 0), _readout.RoleName,
            textWidth - roleOffset, scale, TacticalVisorColors.ForRole(_readout.Role, _readout.Fireteam));
        DrawFitted(screen, _font, origin + (new Vector2(11, 86) * scale), _readout.Position, textWidth, scale, tint);
    }

    internal static UIBox2 GetPanelBounds(UIBox2i viewport, float uiScale, out float scale)
    {
        scale = MathF.Min(uiScale, MathF.Min(viewport.Width / (InstrumentSize.X + (2 * PanelMargin)),
            viewport.Height / (InstrumentSize.Y + (2 * PanelMargin))));
        var bottomRight = (Vector2)viewport.BottomRight - new Vector2(PanelMargin * scale);
        return new UIBox2(bottomRight - (InstrumentSize * scale), bottomRight);
    }

    private static void DrawFitted(DrawingHandleScreen screen, Font font, Vector2 position, string value,
        float width, float scale, Color color)
    {
        if (width <= 0f)
            return;

        var measured = screen.GetDimensions(font, value, scale).X;
        if (measured > width)
            scale *= width / measured;

        screen.DrawString(font, position, value, scale, color);
    }
}
