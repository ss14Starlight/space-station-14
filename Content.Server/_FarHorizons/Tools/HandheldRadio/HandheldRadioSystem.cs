using Robust.Server.GameObjects;
using Content.Shared._FarHorizons.Tools.HandheldRadio;
using Content.Shared.Interaction.Events;
using Content.Shared.Examine;
using Content.Shared.Speech;
using Content.Server.Interaction;
using Content.Shared.Chat;
using Content.Server._Starlight.Language;
using Content.Server.Chat.Systems;
using Content.Shared.Verbs;
using Content.Server.Popups;
using Content.Shared._Starlight.Language;
using Content.Server.Radio.EntitySystems;
using Content.Shared._Starlight.Speech;
using Content.Shared._Starlight.Tools.HandheldRadio;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;

namespace Content.Server._FarHorizons.Tools.HandheldRadio;

public sealed partial class HandheldRadioSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _uiSystem = default!;
    [Dependency] private InteractionSystem _interaction = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private PopupSystem _popup = default!;

    private readonly Dictionary<float, HashSet<Entity<HandheldRadioComponent>>> _frequencyCache = [];

    private readonly HashSet<(float, EntityUid, string)> _recentlySent = [];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HandheldRadioComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<HandheldRadioComponent, HandheldRadioControlsChangedEvent>(OnControlsChanged); // Starlight
        SubscribeLocalEvent<HandheldRadioComponent, DroppedEvent>(OnDropped);
        SubscribeLocalEvent<HandheldRadioComponent, ListenAttemptEvent>(OnAttemptListen);
        SubscribeLocalEvent<HandheldRadioComponent, ListenEvent>(OnListen);
        SubscribeLocalEvent<HandheldRadioComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAlternativeVerb);

        RefreshCache();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _recentlySent.Clear();
    }

    private void OnGetAlternativeVerb(Entity<HandheldRadioComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract) // Starlight
            return;

        AlternativeVerb microphoneSwitch = new()
        {
            Act = () =>
            {
                _controls.SetMicrophoneEnabled((ent.Owner, ent.Comp), !ent.Comp.MicEnabled);
                var state = GetStateName(ent.Comp.MicEnabled);
                var message = Loc.GetString("handheld-radio-verb-mic-switched", ("state", state));
                _popup.PopupEntity(message, ent);
            },
            Category = VerbCategory.Switch,
            Text = Loc.GetString("handheld-radio-verb-mic"),
            Priority = 2
        };

        AlternativeVerb speakerSwitch = new()
        {
            Act = () =>
            {
                _controls.SetSpeakerEnabled((ent.Owner, ent.Comp), !ent.Comp.SpeakerEnabled);
                var state = GetStateName(ent.Comp.SpeakerEnabled);
                var message = Loc.GetString("handheld-radio-verb-speaker-switched", ("state", state));
                _popup.PopupEntity(message, ent);
            },
            Category = VerbCategory.Switch,
            Text = Loc.GetString("handheld-radio-verb-speaker"),
            Priority = 1
        };

        args.Verbs.Add(microphoneSwitch);
        args.Verbs.Add(speakerSwitch);
    }

    private void OnDropped(Entity<HandheldRadioComponent> ent, ref DroppedEvent args)
    {
        if (!TryComp(ent, out UserInterfaceComponent? ui_comp) ||
            !_uiSystem.HasUi(ent, HandheldRadioUiKey.Key))
            return;

        _uiSystem.CloseUi((ent, ui_comp), HandheldRadioUiKey.Key);
    }

    private void OnExamine(Entity<HandheldRadioComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(HandheldRadioComponent)))
        {
            var freq = ent.Comp.CurrentFrequency.ToString("0.0");
            var mic = GetStateName(ent.Comp.MicEnabled); // Starlight
            var speaker = GetStateName(ent.Comp.SpeakerEnabled); // Starlight

            args.PushMarkup(Loc.GetString("handheld-radio-ui-examine-frequency", ("frequency", freq)));
            args.PushMarkup(Loc.GetString("handheld-radio-ui-examine-mic", ("mic", mic)));
            args.PushMarkup(Loc.GetString("handheld-radio-ui-examine-speaker", ("speaker", speaker)));
        }
    }

    private void OnAttemptListen(Entity<HandheldRadioComponent> ent, ref ListenAttemptEvent args)
    {
        if (!ent.Comp.MicEnabled ||
            HasComp<HandheldRadioComponent>(args.Source) ||
            HasComp<RadioSpeakerComponent>(args.Source) || // Starlight
            !TryComp(args.Source, out TransformComponent? source_tf) ||
            !TryComp(ent, out TransformComponent? target_tf) ||
            !_interaction.InRangeUnobstructed((args.Source, source_tf), (ent, target_tf), ent.Comp.MicListeningRange))
                args.Cancel();
    }

    private void OnListen(Entity<HandheldRadioComponent> ent, ref ListenEvent args)
    {
        var language = args.Language ?? _language.GetLanguage(args.Source);
        if (!language.Speech.AllowRadio)
            return;

        // Starlight-start
        var transmission = (ent.Comp.CurrentFrequency, args.Source, args.Message);
        if (_recentlySent.Contains(transmission))
            return;

        SpeechMessage? message = null;
        foreach (var channel in _prototype.EnumeratePrototypes<RadioChannelPrototype>())
        {
            if (!RadioSystem.MatchesFrequency(ent.Comp.CurrentFrequency, channel.Frequency))
                continue;

            if (message is null)
            {
                _recentlySent.Add(transmission);
                message = new SpeechMessage
                {
                    Text = args.Message,
                    Tts = args.Tts ?? args.Message,
                    OriginalText = args.OriginalMessage,
                };
            }

            _radio.SendRadioMessage(args.Source, message, channel, ent, language);
        }
        // Starlight-end

        if (message is null)
            RelayMessage(ent, args.Source, args.Message, language);
    }

    private void RelayMessage(Entity<HandheldRadioComponent> radio, EntityUid source, string message, LanguagePrototype language)
    {
        var tunedFrequency = radio.Comp.CurrentFrequency; // Starlight
        if (!_frequencyCache.TryGetValue(tunedFrequency, out var freq) ||
            freq == null ||
            !TryComp(radio, out TransformComponent? senderTf) ||
            !TryComp(source, out MetaDataComponent? sourceMeta))
            return;

        // Starlight-start
        var frequency = (int)MathF.Round(tunedFrequency * 10f);
        if (_jammer.ShouldCancel((radio.Owner, senderTf), frequency))
            return;

        _recentlySent.Add((tunedFrequency, source, message));
        // Starlight-end

        foreach (var targetRadio in freq)
        {
            if (targetRadio == radio ||
                !targetRadio.Comp.SpeakerEnabled ||
                !TryComp(targetRadio, out TransformComponent? targetTf) ||
                !TryComp(targetRadio, out MetaDataComponent? targetMeta))
                continue;

            if (senderTf.MapID != targetTf.MapID && !targetRadio.Comp.RecievesFromAnyMap)
                continue;

            if (_jammer.ShouldCancel((targetRadio.Owner, targetTf), frequency)) // Starlight
                continue;

            var nameEvent = new TransformSpeakerNameEvent(source, Name(source, sourceMeta));
            RaiseLocalEvent(source, nameEvent);

            var name = Loc.GetString("speech-name-relay",
                ("speaker", Name(targetRadio, targetMeta)),
                ("originalName", nameEvent.VoiceName));
            _chat.TrySendInGameICMessage(targetRadio, message, InGameICChatType.Whisper, ChatTransmitRange.GhostRangeLimit, nameOverride: name, checkRadioPrefix: false, languageOverride: language);
        }
    }

    private void RefreshCache()
    {
        _frequencyCache.Clear();
        var query = EntityQueryEnumerator<HandheldRadioComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!_frequencyCache.TryGetValue(comp.CurrentFrequency, out var value) || value is null)
                _frequencyCache[comp.CurrentFrequency] = [];

            _frequencyCache[comp.CurrentFrequency].Add((uid, comp));
        }
    }
}
