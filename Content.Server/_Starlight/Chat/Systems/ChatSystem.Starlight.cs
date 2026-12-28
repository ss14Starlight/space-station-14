using Content.Server._Starlight.TextToSpeech;
using Content.Shared._Starlight.Language;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Station.Components;
using Robust.Shared.Audio;
using Robust.Shared.Random;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    /// <summary>
    /// Dispatches an announcement from the Communications Console, replacing the default announcement.
    /// </summary>
    /// <param name="source">The entity making the announcement (Communications Console entity)</param>
    /// <param name="message">The contents of the message</param>
    /// <param name="sender">The sender name</param>
    /// <param name="playSound">Play the announcement sound</param>
    /// <param name="announcementSound">Sound to play</param>
    /// <param name="colorOverride">Optional color for the announcement message</param>
    public void DispatchCommunicationsConsoleAnnouncement(
        EntityUid source,
        string message,
        string? sender = null,
        bool playSound = true,
        SoundSpecifier? announcementSound = null,
        EntityUid? speaker = null,
        Color? colorOverride = null)
    {
        sender ??= Loc.GetString("chat-manager-sender-announcement");

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message)));

        var station = _stationSystem.GetOwningStation(source);

        if (station == null)
        {
            // you can't make a communications console announcement without a station
            return;
        }

        if (!TryComp<StationDataComponent>(station, out var stationDataComp)) return;

        var filter = _stationSystem.GetInStation(stationDataComp);

        _chatManager.ChatMessageToManyFiltered(filter, ChatChannel.Radio, message, wrappedMessage, source, false, true, colorOverride);

        SoundSpecifier? commsConsoleSound = null; // resolve outside so the event below reports the sound actually played.
        if (playSound)
        {
            commsConsoleSound = announcementSound ?? new SoundPathSpecifier("/Audio/_Starlight/Announcements/announce2.ogg");
            var resolvedSound = _audio.ResolveSound(commsConsoleSound);
            _audio.PlayGlobal(resolvedSound, filter, true, AudioParams.Default.WithVolume(-2f));
        }

        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            AnnouncementSound = commsConsoleSound,
            Message = message,
            SpeakerUid = speaker.HasValue ? GetNetEntity(speaker.Value) : null,
            Receivers = filter
        });

        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Communications Console Announcement on {station} from {sender}: {message}");
    }

    private string WrapAnonymizedMessage(ChatChannel channel, EntityUid source, string content, string unknownName, LanguagePrototype language, string fallback, bool isObfuscated = false) =>
        channel switch
        {
            ChatChannel.Local => WrapPublicMessage(source, unknownName, content, language: language, obfuscated: isObfuscated),
            ChatChannel.Whisper => WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", unknownName, content, language),
            ChatChannel.Emotes => Loc.GetString("chat-manager-entity-me-wrap-message", ("entityName", unknownName), ("entity", source), ("message", content)),
            ChatChannel.LOOC => Loc.GetString("chat-manager-entity-looc-wrap-message", ("entityName", unknownName), ("message", FormattedMessage.EscapeText(content))),
            _ => fallback
        };

    /// <summary>
    ///     Wraps a message sent by the specified entity into an "x says y" string.
    /// </summary>
    public string WrapPublicMessage(EntityUid source, string name, string message, LanguagePrototype? language = null, bool? obfuscated = false)
    {
        if (obfuscated == true
            && language is not null
            && language.Speech.ObfuscationFont == true)
            return WrapMessage("chat-manager-entity-say-wrap-message", InGameICChatType.Speak, source, name, message, language, obfuscated);

        var wrapId = GetSpeechVerb(source, message).Bold ? "chat-manager-entity-say-bold-wrap-message" : "chat-manager-entity-say-wrap-message";
        return WrapMessage(wrapId, InGameICChatType.Speak, source, name, message, language, obfuscated);
    }

    /// <summary>
    ///     Wraps a message whispered by the specified entity into an "x whispers y" string.
    /// </summary>
    public string WrapWhisperMessage(EntityUid source, LocId defaultWrap, string entityName, string message, LanguagePrototype? language = null, bool? obfuscated = false) => WrapMessage(defaultWrap, InGameICChatType.Whisper, source, entityName, message, language, obfuscated);

    /// <summary>
    ///     Wraps a message sent by the specified entity into the specified wrap string.
    /// </summary>
    public string WrapMessage(LocId wrapId, InGameICChatType chatType, EntityUid source, string entityName, string message, LanguagePrototype? language, bool? obfuscated = false)
    {
        language ??= _language.GetLanguage(source);
        if (language.Speech.MessageWrapOverrides.TryGetValue(chatType, out var wrapOverride))
            wrapId = wrapOverride;

        var speech = GetSpeechVerb(source, message);
        var verbId = language.Speech.SpeechVerbOverrides is { } verbsOverride
            ? _random.Pick(verbsOverride).ToString()
            : _random.Pick(speech.SpeechVerbStrings);
        var color = DefaultSpeakColor;
        if (language.Speech.Color is { } colorOverride)
            color = Color.InterpolateBetween(color, colorOverride, colorOverride.A);

        var namestring = entityName;
        if (_language.GetLanguageIcon(language, obfuscated ?? false))
            namestring = $"[icon src=\"{language.Icon}\" tooltip=\"{language.Name}\"] {entityName}";

        var fonttype = language.Speech.FontId ?? speech.FontId;
        if ((language.Speech.ObfuscationFont ?? false) && (!obfuscated ?? false))
            fonttype = speech.FontId;

        // Apply default styling before the font tag so it does not replace a language's custom font.
        if (fonttype == "Default")
        {
            if (chatType == InGameICChatType.Whisper)
                fonttype = "DefaultItalic";
            else if (speech.Bold)
                fonttype = "DefaultBold";
        }

        return Loc.GetString(wrapId,
            ("color", color),
            ("entityName", namestring),
            ("verb", Loc.GetString(verbId)),
            ("fontType", fonttype),
            ("fontSize", language.Speech.FontSize ?? speech.FontSize),
            ("message", message));
    }
}
