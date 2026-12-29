using System.Diagnostics.CodeAnalysis;
using Content.Shared._FarHorizons.Tools.HandheldRadio;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Radio;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Radio;
using Content.Shared.StatusIcon;
using Robust.Shared.Player;

//ReSharper disable once CheckNamespace

namespace Content.Server.Radio.EntitySystems;

public sealed partial class RadioSystem
{
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ISharedPlayerManager _playerManager = default!;

    [Dependency] private EntityQuery<HandheldRadioComponent> _handheldRadioQuery = default!;

    private bool IsTunedReceiver(EntityUid receiver, int frequency) =>
        _handheldRadioQuery.TryComp(receiver, out var radio) &&
        radio.SpeakerEnabled &&
        MatchesFrequency(radio.CurrentFrequency, frequency);

    // Named channel frequencies are stored in tenths.
    internal static bool MatchesFrequency(float tunedFrequency, int channelFrequency) =>
        tunedFrequency == channelFrequency / 10f;

    private bool SendRadioMessageSL(EntityUid messageSource, RadioChannelPrototype channel, ref LanguagePrototype? language)
    {
        if (channel.AutoTranslate is not null)
            language = _language.GetLanguagePrototype(channel.AutoTranslate.Value);

        language ??= _language.GetLanguage(messageSource);

        if ((!language.Speech.AllowRadio && language.Speech.RadioChannel is not null && language.Speech.RadioChannel != channel)
            || (!language.Speech.AllowRadio && language.Speech.RadioChannel is null))
            return true;

        return !CanTransmitRadioSpeech(messageSource);
    }

    /// <summary>
    /// Checks the original speaker's condition and notifies them if their radio speech is blocked.
    /// </summary>
    internal bool CanTransmitRadioSpeech(EntityUid messageSource)
    {
        if (!_mobState.IsSoftCritical(messageSource))
            return true;

        if (_playerManager.TryGetSessionByEntity(messageSource, out var session))
            _popup.PopupEntity(Loc.GetString("radio-failed-to-send-soft-critical"), messageSource, session, PopupType.Medium);

        return false;
    }

    private bool TryGetRadioJobIconOverride(EntityUid messageSource, [NotNullWhen(true)] out JobIconPrototype? icon)
    {
        icon = null;

        var ev = new GetRadioJobIconEvent();
        RaiseLocalEvent(messageSource, ev);

        return ev.JobIcon is { } id && _prototype.TryIndex(id, out icon);
    }
}
