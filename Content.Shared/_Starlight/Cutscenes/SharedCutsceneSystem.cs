using System.Diagnostics.CodeAnalysis;
using Content.Shared._Starlight.Video;
using Content.Shared.ActionBlocker;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.Emoting;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Speech;
using Content.Shared.Throwing;
using Robust.Shared.ContentPack;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Cutscenes;

public abstract partial class SharedCutsceneSystem : EntitySystem
{
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private PullingSystem _pulling = default!;

    private readonly Dictionary<ResPath, SlvVideoHeader?> _headers = new();

    public bool TryGetVideoHeader(ResPath path, [NotNullWhen(true)] out SlvVideoHeader? header)
    {
        if (_headers.TryGetValue(path, out header))
            return header != null;

        try
        {
            using var stream = _resources.ContentFileRead(path);
            header = SlvVideoHeader.Read(stream);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to read cutscene video {path}: {e.Message}");
            header = null;
        }

        _headers[path] = header;
        return header != null;
    }

    /// <summary>
    /// Time it takes to play every segment, without any extra hold added by the server.
    /// Segments with a broken video are counted as their hold only, the same way the client skips them.
    /// </summary>
    public TimeSpan GetDuration(CutscenePrototype cutscene)
    {
        var total = TimeSpan.Zero;
        foreach (var segment in cutscene.Segments)
        {
            if (TryGetVideoHeader(segment.Video, out var header))
                total += header.Duration;

            total += segment.Hold;
        }

        return total;
    }

    #region Freeze

    [SubscribeLocalEvent]
    private void OnStartup(Entity<CutsceneFrozenComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<PullableComponent>(ent, out var pullable))
            _pulling.TryStopPull(ent, pullable);

        _blocker.UpdateCanMove(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<CutsceneFrozenComponent> ent, ref ComponentShutdown args)
        => _blocker.UpdateCanMove(ent);

    [SubscribeLocalEvent]
    private void OnUpdateCanMove(Entity<CutsceneFrozenComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnBeforeDamage(Entity<CutsceneFrozenComponent> ent, ref BeforeDamageChangedEvent args)
        => args.Cancelled = true;

    [SubscribeLocalEvent]
    private void OnInteractAttempt(Entity<CutsceneFrozenComponent> ent, ref InteractionAttemptEvent args)
        => args.Cancelled = true;

    [SubscribeLocalEvent]
    private void OnInGameOoc(Entity<CutsceneFrozenComponent> ent, ref InGameOocMessageAttemptEvent args)
        => args.Cancelled = true;

    [SubscribeLocalEvent]
    private void OnPullAttempt(Entity<CutsceneFrozenComponent> ent, ref PullAttemptEvent args)
        => args.Cancelled = true;

    [SubscribeLocalEvent]
    private void OnUseAttempt(Entity<CutsceneFrozenComponent> ent, ref UseAttemptEvent args)
        => args.Cancel();

    [SubscribeLocalEvent]
    private void OnPickupAttempt(Entity<CutsceneFrozenComponent> ent, ref PickupAttemptEvent args)
        => args.Cancel();

    [SubscribeLocalEvent]
    private void OnThrowAttempt(Entity<CutsceneFrozenComponent> ent, ref ThrowAttemptEvent args)
        => args.Cancel();

    [SubscribeLocalEvent]
    private void OnAttackAttempt(Entity<CutsceneFrozenComponent> ent, ref AttackAttemptEvent args)
        => args.Cancel();

    [SubscribeLocalEvent]
    private void OnChangeDirectionAttempt(Entity<CutsceneFrozenComponent> ent, ref ChangeDirectionAttemptEvent args)
        => args.Cancel();

    [SubscribeLocalEvent]
    private void OnEmoteAttempt(Entity<CutsceneFrozenComponent> ent, ref EmoteAttemptEvent args)
        => args.Cancel();

    [SubscribeLocalEvent]
    private void OnSpeakAttempt(Entity<CutsceneFrozenComponent> ent, ref SpeakAttemptEvent args)
        => args.Cancel();

    #endregion
}
