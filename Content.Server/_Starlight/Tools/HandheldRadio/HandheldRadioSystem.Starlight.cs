using Content.Server.Radio.EntitySystems;
using Content.Shared._FarHorizons.Tools.HandheldRadio;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Speech;
using Content.Shared._Starlight.Tools.HandheldRadio;
using Content.Shared.Radio;
using Content.Shared.Speech;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Server._FarHorizons.Tools.HandheldRadio;

public sealed partial class HandheldRadioSystem
{
    [Dependency] private SharedHandheldRadioSystem _controls = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private JammerSystem _jammer = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private void OnControlsChanged(Entity<HandheldRadioComponent> radio, ref HandheldRadioControlsChangedEvent args) => RefreshCache();

    private string GetStateName(bool enabled) => Loc.GetString(enabled ? "handheld-radio-verb-on-state" : "handheld-radio-verb-off-state");

    /// <summary>
    /// Sends speech on the named channels that use the radio's tuned frequency.
    /// </summary>
    /// <returns>Whether any named channel uses this frequency.</returns>
    private bool HandleNamedFrequency(Entity<HandheldRadioComponent> radio, ListenEvent speech, LanguagePrototype language)
    {
        var frequency = radio.Comp.CurrentFrequency;
        var hasNamedChannel = false;
        SpeechMessage? message = null;

        foreach (var channel in _prototype.EnumeratePrototypes<RadioChannelPrototype>())
        {
            if (!RadioSystem.MatchesFrequency(frequency, channel.Frequency))
                continue;

            hasNamedChannel = true;
            if (!_recentlySent.Add((frequency, speech.Source, speech.Message, channel.ID)))
                continue;

            message ??= new SpeechMessage
            {
                Text = speech.Message,
                Tts = speech.Tts ?? speech.Message,
                OriginalText = speech.OriginalMessage,
            };

            _radio.SendRadioMessage(speech.Source, message, channel, radio, language);
        }

        return hasNamedChannel;
    }
}
