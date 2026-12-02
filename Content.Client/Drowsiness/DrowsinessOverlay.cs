using System.Linq;
using Content.Shared.Drowsiness;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Drowsiness;

public sealed partial class DrowsinessOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Shader = "Drowsiness";

    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IEntitySystemManager _sysMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    private readonly StatusEffectsSystem _statusEffects = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;
    private readonly ShaderInstance _drowsinessShader;

    private const float PowerDivisor = 250.0f;
    private const float Intensity = 0.2f; // for adjusting the visual scale

    public DrowsinessOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = -50; // Starlight
        InitializeStarlight(); // Starlight

        _statusEffects = _sysMan.GetEntitySystem<StatusEffectsSystem>();

        _drowsinessShader = _prototypeManager.Index(Shader).InstanceUnique();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        // Starlight - start
        var viewers = _remoteControl.GetViewportEntities().ToHashSet();
        foreach (var viewer in _currentPower.Keys.ToArray())
        {
            if (!viewers.Contains(viewer))
                _currentPower.Remove(viewer);
        }

        foreach (var viewer in viewers)
        {
            if (!_statusEffects.TryGetEffectsEndTimeWithComp<DrowsinessStatusEffectComponent>(viewer, out var endTime))
            {
                _currentPower.Remove(viewer);
                continue;
            }

            endTime ??= TimeSpan.MaxValue;
            var timeLeft = (float)(endTime - _timing.CurTime).Value.TotalSeconds;
            var currentPower = _currentPower.GetValueOrDefault(viewer);
            _currentPower[viewer] = currentPower +
                                    (8f * ((0.5f * timeLeft) - currentPower) * args.DeltaSeconds / (timeLeft + 1));
        }
        // Starlight - end
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // Starlight - start
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out _))
            return false;

        return GetVisualScale(viewer) > 0;
        // Starlight - end
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        // Starlight - start
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer))
            return;
        // Starlight - end

        var handle = args.WorldHandle;
        _drowsinessShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _drowsinessShader.SetParameter("Strength", GetVisualScale(viewer) * Intensity); // Starlight
        handle.UseShader(_drowsinessShader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
