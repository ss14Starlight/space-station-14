using System.Globalization;
using System.Linq;
using System.Text;
using Content.Server._Starlight.Language;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.Speech.EntitySystems;
using Content.Server.Speech.Prototypes;
using Content.Server.Station.Systems;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Speech;
using Content.Shared.ActionBlocker;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Ghost;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Systems;
using Content.Shared.Players;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Popups;
using Content.Shared.Radio;
// Starlight Start
using Content.Shared.Station.Components;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Replays;
using Robust.Shared.Utility;
// Starlight Start
using Content.Shared._Starlight.Chat;
using Content.Shared._Starlight.Language.Systems;
using Content.Shared.Humanoid;
using Content.Shared._Starlight.Radio;
using Content.Server._Starlight.TextToSpeech;
using Content.Server._Starlight.Sound;
using Content.Shared._Starlight.Humanoid.IgnoreHumanoids;
using Content.Shared._Starlight.CCVar;
// Starlight End

namespace Content.Server.Chat.Systems;

// TODO refactor whatever active warzone this class and chatmanager have become
/// <summary>
///     ChatSystem is responsible for in-simulation chat handling, such as whispering, speaking, emoting, etc.
///     ChatSystem depends on ChatManager to actually send the messages.
/// </summary>
public sealed partial class ChatSystem : SharedChatSystem
{
    [Dependency] private IReplayRecordingManager _replay = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IChatSanitizationManager _sanitizer = default!;
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private StationSystem _stationSystem = default!;
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ReplacementAccentSystem _wordreplacement = default!;
    [Dependency] private ExamineSystemShared _examineSystem = default!;
    #region Starlight
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private SharedPopupSystem _popups = default!;
    [Dependency] private INetConfigurationManager _netConfigurationManager = default!;
    #endregion Starlight

    public const float DefaultObfuscationFactor = 0.2f; // Percentage of symbols in a whispered message that can be seen even by "far" listeners - Starlight
    public readonly Color DefaultSpeakColor = Color.LightGray; // Starlight

    private bool _loocEnabled = true;
    private bool _deadLoocEnabled;
    private bool _critLoocEnabled;
    private readonly bool _adminLoocEnabled = true;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_configurationManager, CCVars.LoocEnabled, OnLoocEnabledChanged, true);
        Subs.CVar(_configurationManager, CCVars.DeadLoocEnabled, OnDeadLoocEnabledChanged, true);
        Subs.CVar(_configurationManager, CCVars.CritLoocEnabled, OnCritLoocEnabledChanged, true);

        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnGameChange);
    }

    private void OnLoocEnabledChanged(bool val)
    {
        if (_loocEnabled == val) return;

        _loocEnabled = val;
        _chatManager.DispatchServerAnnouncement(
            Loc.GetString(val ? "chat-manager-looc-chat-enabled-message" : "chat-manager-looc-chat-disabled-message"));
    }

    private void OnDeadLoocEnabledChanged(bool val)
    {
        if (_deadLoocEnabled == val) return;

        _deadLoocEnabled = val;
        _chatManager.DispatchServerAnnouncement(
            Loc.GetString(val ? "chat-manager-dead-looc-chat-enabled-message" : "chat-manager-dead-looc-chat-disabled-message"));
    }

    private void OnCritLoocEnabledChanged(bool val)
    {
        if (_critLoocEnabled == val)
            return;

        _critLoocEnabled = val;
        _chatManager.DispatchServerAnnouncement(
            Loc.GetString(val ? "chat-manager-crit-looc-chat-enabled-message" : "chat-manager-crit-looc-chat-disabled-message"));
    }

    private void OnGameChange(GameRunLevelChangedEvent ev)
    {
        switch (ev.New)
        {
            case GameRunLevel.InRound:
                if (!_configurationManager.GetCVar(CCVars.OocEnableDuringRound))
                    _configurationManager.SetCVar(CCVars.OocEnabled, false);
                break;
            case GameRunLevel.PostRound:
            case GameRunLevel.PreRoundLobby:
                if (!_configurationManager.GetCVar(CCVars.OocEnableDuringRound))
                    _configurationManager.SetCVar(CCVars.OocEnabled, true);
                break;
        }
    }

    /// <inheritdoc />
    public override void TrySendInGameICMessage(
        EntityUid source,
        SpeechMessage message, // Starlight
        InGameICChatType desiredType,
        bool hideChat,
        bool hideLog = false,
        IConsoleShell? shell = null,
        ICommonSession? player = null,
        string? nameOverride = null,
        bool checkRadioPrefix = true,
        bool ignoreActionBlocker = false)
    {
        TrySendInGameICMessage(source, message, desiredType, hideChat ? ChatTransmitRange.HideChat : ChatTransmitRange.Normal, hideLog, shell, player, nameOverride, checkRadioPrefix, ignoreActionBlocker);
    }

    /// <inheritdoc />
    public override void TrySendInGameICMessage(
        EntityUid source,
        SpeechMessage message, // Starlight
        InGameICChatType desiredType,
        ChatTransmitRange range,
        bool hideLog = false,
        IConsoleShell? shell = null,
        ICommonSession? player = null,
        string? nameOverride = null,
        bool checkRadioPrefix = true,
        bool ignoreActionBlocker = false,
        LanguagePrototype? languageOverride = null // Starlight
        )
    {
        if (TryComp<GhostComponent>(source, out var ghost) && !ghost.BypassGhostChat) // Starlight-edit: ghost admemes
        {
            // Ghosts can only send dead chat messages, so we'll forward it to InGame OOC.
            TrySendInGameOOCMessage(source, message.Text, InGameOOCChatType.Dead, range == ChatTransmitRange.HideChat, shell, player); // Starlight
            return;
        }

        if (player != null && _chatManager.HandleRateLimit(player) != RateLimitStatus.Allowed)
            return;

        // Sus
        if (player?.AttachedEntity is { Valid: true } entity && source != entity)
        {
            return;
        }

        if (!CanSendInGame(message.Text, shell, player)) // Starlight
            return;

        ignoreActionBlocker = CheckIgnoreSpeechBlocker(source, ignoreActionBlocker);

        // this method is a disaster
        // every second i have to spend working with this code is fucking agony
        // scientists have to wonder how any of this was merged
        // coding any game admin feature that involves chat code is pure torture
        // changing even 10 lines of code feels like waterboarding myself
        // and i dont feel like vibe checking 50 code paths
        // so we set this here
        // todo free me from chat code
        if (player != null)
        {
            _chatManager.EnsurePlayer(player.UserId).AddEntity(GetNetEntity(source));
        }

        if (desiredType == InGameICChatType.Speak && message.Text.StartsWith(LocalPrefix)) //Starlight
        {
            // prevent radios and remove prefix.
            checkRadioPrefix = false;
            message.Text = message.Text[1..]; //Starlight
        }

        // Starlight begin
        LanguagePrototype language;

        if (message.Text.StartsWith(SharedLanguageSystem.ChatPrefixChar))
        {
            language = _language.GetLanguageFromPrefix(source, ref message.Text, out _, true);
            // remove prefix from tts property. luckily this is being done before anything else so i get to just set it directly, yay me!
            message.Tts = message.Text;
        }
        else language = languageOverride ?? _language.GetLanguage(source);
        // Starlight end

        bool shouldCapitalize = (desiredType != InGameICChatType.Emote);
        bool shouldPunctuate = _configurationManager.GetCVar(CCVars.ChatPunctuation) || (player != null && _netConfigurationManager.GetClientCVar(player.Channel, StarlightCCVars.AutoPunctuate)); // Starlight - Auto-punctuate support
        // Capitalizing the word I only happens in English, so we check language here
        bool shouldCapitalizeTheWordI = (!CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Parent.Name == "en")
            || (CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Name == "en");

        message.Text = SanitizeInGameICMessage(source, message.Text, out var emoteStr, shouldCapitalize, shouldPunctuate, shouldCapitalizeTheWordI); //Starlight
        message.OriginalText = message.Text; // starlight

        // Was there an emote in the message? If so, send it.
        if (player != null && emoteStr != message.Text && emoteStr != null) // Starlight
        {
            SendEntityEmote(source, emoteStr, range, nameOverride, language, ignoreActionBlocker); // Starlight
        }

        // This can happen if the entire string is sanitized out.
        if (string.IsNullOrEmpty(message.Text)) //Starlight
            return;

        // Starlight being
        if (language.Speech.ChatTypeOverride is { } chatTypeOverride)
            desiredType = chatTypeOverride;

        // This message may have a radio prefix, and should then be whispered to the resolved radio channel
        if (checkRadioPrefix)
        {
            if (TryProcessRadioMessage(source, message.Text, out var modMessage, out var channel, out var customChannel))
            {
                if (language.Speech.RadioChannel is not null)
                    _language.SendEntityRadioLanguage(source, modMessage, language.Speech.RadioChannel.Value, language);

                if (!language.Speech.BlockSpeech)
                    SendEntityWhisper(source, modMessage, range, channel, nameOverride, language, hideLog, ignoreActionBlocker, customChannel);

                return;
            }
        }

        if (language.Speech.RadioChannel is not null)
            _language.SendEntityRadioLanguage(source, message.Text, language.Speech.RadioChannel.Value, language);

        if (language.Speech.BlockSpeech)
            return;

        if (desiredType == InGameICChatType.Speak && _mobStateSystem.IsSoftCritical(source))
            desiredType = InGameICChatType.Whisper;
        // Starlight end

        // Otherwise, send whatever type.
        switch (desiredType)
        {
            case InGameICChatType.Speak:
                SendEntitySpeak(source, message, range, nameOverride, language, hideLog, ignoreActionBlocker); // Starlight
                break;
            case InGameICChatType.Whisper:
                SendEntityWhisper(source, message, range, null, nameOverride, language, hideLog, ignoreActionBlocker); // Starlight
                break;
            case InGameICChatType.Emote:
                SendEntityEmote(source, message.Text, range, nameOverride, language, hideLog: hideLog, ignoreActionBlocker: ignoreActionBlocker); // Starlight
                break;
        }
    }

    /// <inheritdoc />
    public override void TrySendInGameOOCMessage(
        EntityUid source,
        string message,
        InGameOOCChatType type,
        bool hideChat,
        IConsoleShell? shell = null,
        ICommonSession? player = null
        )
    {
        if (!CanSendInGame(message, shell, player))
            return;

        if (player != null && _chatManager.HandleRateLimit(player) != RateLimitStatus.Allowed)
            return;

        // It doesn't make any sense for a non-player to send in-game OOC messages, whereas non-players may be sending
        // in-game IC messages.
        if (player?.AttachedEntity is not { Valid: true } entity || source != entity)
            return;

        message = SanitizeInGameOOCMessage(message);

        var sendType = type;
        // If dead player LOOC is disabled, unless you are an admin with Moderator perms, send dead messages to dead chat
        if ((_adminManager.IsAdmin(player) && _adminManager.HasAdminFlag(player, AdminFlags.Moderator)) // Override if admin
            || _deadLoocEnabled
            || (!HasComp<GhostComponent>(source) && !_mobStateSystem.IsDead(source))) // Check that player is not dead
        {
        }
        else
            sendType = InGameOOCChatType.Dead;

        // If crit player LOOC is disabled, don't send the message at all.
        // Starlight edit Start
        var critCheckEvent = new LoocCritCheckEvent(source);
        RaiseLocalEvent(source, critCheckEvent, true);
        if (!_critLoocEnabled && _mobStateSystem.IsCritical(source) && !critCheckEvent.AllowCritLooc)
            // Starlight edit End
            return;

        // Systems can differentiate Looc and DeadChat by type, and cancel the speak attempt if necessary.
        var ev = new InGameOocMessageAttemptEvent(player, sendType);
        RaiseLocalEvent(source, ref ev, true);
        if (ev.Cancelled)
            return;

        switch (sendType)
        {
            case InGameOOCChatType.Dead:
                SendDeadChat(source, player, message, hideChat);
                break;
            case InGameOOCChatType.Looc:
                SendLOOC(source, player, message, hideChat);
                break;
        }
    }

    #region Announcements

    /// <inheritdoc />
    public override void DispatchGlobalAnnouncement(
        SpeechMessage message, // Starlight
        string? sender = null,
        bool playSound = true,
        SoundSpecifier? announcementSound = null,
        Color? colorOverride = null,
        EntityUid? speaker = null // Starlight
        )
    {
        sender ??= Loc.GetString("chat-manager-sender-announcement");

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message.Text))); // Starlight
        // Starlight-start
        var chatFilter = SendImpairedAnnouncement(Filter.Broadcast(), message.Text, sender, default, colorOverride);
        _chatManager.ChatMessageToManyFiltered(chatFilter, ChatChannel.Radio, message.Text, wrappedMessage, default, false, true, colorOverride);
        // Starlight-end
        if (playSound)
        {
            _audio.PlayGlobal(announcementSound ?? DefaultAnnouncementSound, Filter.Broadcast(), true, AudioParams.Default.WithVolume(-2f));
        }
        // Starlight start
        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            Message = message,
            Receivers = Filter.Broadcast(),
            SpeakerUid = speaker.HasValue ? GetNetEntity(speaker.Value) : null,
            AnnouncementSound = playSound ? announcementSound ?? DefaultAnnouncementSound : null, // Starlight: report the sound played (if any) so TTS can wait out the chime.
        });
        // Starlight end
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Global station announcement from {sender}: {message.Text}");// Starlight
    }

    /// <inheritdoc />
    public override void DispatchFilteredAnnouncement(
        Filter filter,
        SpeechMessage message, // Starlight
        EntityUid? source = null,
        string? sender = null,
        bool playSound = true,
        SoundSpecifier? announcementSound = null,
        Color? colorOverride = null,
        bool recordToReplay = true) // Starlight
    {
        sender ??= Loc.GetString("chat-manager-sender-announcement");

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message.Text))); // Starlight
        // Starlight-start
        var chatFilter = SendImpairedAnnouncement(filter, message.Text, sender, source ?? default, colorOverride);
        _chatManager.ChatMessageToManyFiltered(chatFilter, ChatChannel.Radio, message.Text, wrappedMessage, source ?? default, false, recordToReplay, colorOverride);
        // Starlight-end
        if (playSound)
        {
            _audio.PlayGlobal(announcementSound ?? DefaultAnnouncementSound, filter, recordToReplay, AudioParams.Default.WithVolume(-2f)); // Starlight-edit
        }
        // Starlight start
        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            AnnouncementSound = playSound ? announcementSound ?? DefaultAnnouncementSound : null, // Starlight: report the sound played (if any) so TTS can wait out the chime.
            Message = message,
            Receivers = filter
        });
        // Starlight end
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Station Announcement from {sender}: {message.Text}");
    }

    /// <inheritdoc />
    public override void DispatchStationAnnouncement(
        EntityUid source,
        SpeechMessage message, // Starlight
        string? sender = null,
        bool playDefaultSound = true,
        SoundSpecifier? announcementSound = null,
        Color? colorOverride = null)
    {
        sender ??= Loc.GetString("chat-manager-sender-announcement");

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message.Text))); // Starlight
        var station = _stationSystem.GetOwningStation(source);

        if (station == null)
        {
            // you can't make a station announcement without a station
            return;
        }

        if (!TryComp<StationDataComponent>(station, out var stationDataComp)) return;

        var filter = _stationSystem.GetInStation(stationDataComp);

        // Starlight-start
        var chatFilter = SendImpairedAnnouncement(filter, message.Text, sender, source, colorOverride);
        _chatManager.ChatMessageToManyFiltered(chatFilter, ChatChannel.Radio, message.Text, wrappedMessage, source, false, true, colorOverride);
        // Starlight-end

        if (playDefaultSound)
        {
            _audio.PlayGlobal(announcementSound ?? DefaultAnnouncementSound, filter, true, AudioParams.Default.WithVolume(-2f));
        }

        // Starlight start
        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            AnnouncementSound = playDefaultSound ? announcementSound ?? DefaultAnnouncementSound : null, // Starlight: report the sound played (if any) so TTS can wait out the chime.
            Message = message,
            Receivers = filter
        });
        // Starlight end

        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Station Announcement on {station} from {sender}: {message.Text}"); // Starlight
    }

    /// Starlight Start:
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
        EntityUid? speaker = null, // Starlight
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

        // Custom behavior: For example, change the chat channel or message formatting here if needed
        var chatFilter = SendImpairedAnnouncement(filter, message, sender, source, colorOverride);
        _chatManager.ChatMessageToManyFiltered(chatFilter, ChatChannel.Radio, message, wrappedMessage, source, false, true, colorOverride);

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

    // Starlight End

    #endregion

    #region Private API

    private void SendEntitySpeak(
        EntityUid source,
        SpeechMessage message, // Starlight
        ChatTransmitRange range,
        string? nameOverride,
        LanguagePrototype language, // Starlight
        bool hideLog = false,
        bool ignoreActionBlocker = false
        )
    {
        if (!_actionBlocker.CanSpeak(source) && !ignoreActionBlocker)
            return;

        message = TransformSpeech(source, message, language); // Starlight-edit: Languages, tts v5.0

        if (message.Text.Length == 0) // Starlight
            return;
        var original = message.Text; // Starlight
        var speech = GetSpeechVerb(source, message.Text); // Starlight

        // get the entity's apparent name (if no override provided).
        string name;
        if (nameOverride != null)
        {
            name = nameOverride;
        }
        else
        {
            var nameEv = new TransformSpeakerNameEvent(source, Name(source));
            RaiseLocalEvent(source, nameEv);
            name = nameEv.VoiceName;
            // Check for a speech verb override
            if (nameEv.SpeechVerb != null && _prototypeManager.Resolve(nameEv.SpeechVerb, out var proto))
                speech = proto;
        }

        name = FormattedMessage.EscapeText(name);

        // Starlight - Start
        var wrappedMessage = WrapPublicMessage(source, name, message.Text, language: language); // Starlight
        // The chat message obfuscated via language obfuscation.
        var obfuscated = SanitizeInGameICMessage(source, _language.ObfuscateSpeech(message.Text, language), out var emoteStr, true, _configurationManager.GetCVar(CCVars.ChatPunctuation), // Starlight
        (!CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Parent.Name == "en")
        || (CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Name == "en"));
        // The language-obfuscated message wrapped in a "x says y" string.
        var wrappedObfuscated = WrapPublicMessage(source, name, obfuscated, language: language, obfuscated: true);
        // Starlight End

        SendInVoiceRange(ChatChannel.Local, message.Text, wrappedMessage, obfuscated, wrappedObfuscated, source, range, languageOverride: language); // Starlight-edit: Languages and ignoreHumanoidOverlay

        var ev = new EntitySpokeEvent(source, message, null, null, false, language); // Starlight-edit: Languages
        RaiseLocalEvent(source, ev, true);

        // To avoid logging any messages sent by entities that are not players, like vendors, cloning, etc.
        // Also doesn't log if hideLog is true.
        if (!HasComp<ActorComponent>(source) || hideLog)
            return;

        if (original == message.Text) // Starlight
        {
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Say from {source} as {name}: {original}."); // Starlight
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Say from {source}: {original}.");  // Starlight
        }
        else
        {
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Say from {source} as {name}, original: {original}, transformed: {message}."); // Starlight
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Say from {source}, original: {original}, transformed: {message}."); // Starlight
        }
    }

    private void SendEntityWhisper(
        EntityUid source,
        SpeechMessage message, // Starlight
        ChatTransmitRange range,
        RadioChannelPrototype? channel,
        string? nameOverride,
        LanguagePrototype language, // Starlight
        bool hideLog = false,
        bool ignoreActionBlocker = false,
        CustomRadioChannelData? customChannel = null // Starlight
        )
    {
        if (!_actionBlocker.CanSpeak(source) && !ignoreActionBlocker)
            return;

        var original = message.Text; // Starlight
        message.Text = FormattedMessage.RemoveMarkupOrThrow(message.Text);
        message = TransformSpeech(source, message, language); // Starlight-edit: Languages, tts v5.0
        if (message.Text.Length == 0) // Starlight
            return;

        // get the entity's name by visual identity (if no override provided).
        string nameIdentity = FormattedMessage.EscapeText(nameOverride ?? Identity.Name(source, EntityManager));
        // get the entity's name by voice (if no override provided).
        string name;
        if (nameOverride != null)
        {
            name = nameOverride;
        }
        else
        {
            var nameEv = new TransformSpeakerNameEvent(source, Name(source));
            RaiseLocalEvent(source, nameEv);
            name = nameEv.VoiceName;
        }
        name = FormattedMessage.EscapeText(name);

        var languageObfuscatedMessage = SanitizeInGameICMessage(source, _language.ObfuscateSpeech(message.Text, language), out var emoteStr, true, _configurationManager.GetCVar(CCVars.ChatPunctuation),
        (!CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Parent.Name == "en")
        || (CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Name == "en")); // Starlight

        foreach (var (session, data) in GetRecipients(source, WhisperMuffledRange, true)) // Starlight-edit
        {
            if (session.AttachedEntity is not { Valid: true } listener) // Starlight-edit: Languages
                continue;

            // Starlight Start: Ignore humanoid speech.
            if (HasComp<IgnoreHumanoidsComponent>(listener) &&
                HasComp<HumanoidAppearanceComponent>(source))
                continue;
            // Starlight End

            // Moffstation - Start - Radio Host, hide chat messages from station radio
            var rangeCheck = MessageRangeCheck(session, data, range);
            if (rangeCheck == MessageRangeCheckResult.Disallowed)
            // Moffstation - End
                continue; // Won't get logged to chat, and ghosts are too far away to see the pop-up, so we just won't send it to them.

            // Starlight - Start
            var canUnderstandLanguage = _language.CanUnderstand(listener, language.ID);
            // How the entity perceives the message depends on whether it can understand its language
            var perceivedMessage = canUnderstandLanguage ? message.Text : languageObfuscatedMessage; // Starlight
            var obfuscated = canUnderstandLanguage != true;

            if (language.Speech.RequireSound && !data.Observer)
            {
                var hearingLoss = _chatHearing.GetLoss(listener, data.RemoteSource ?? source, HearingMedium.Air, whisper: true, airListener: data.RemoteListener);
                if (hearingLoss >= ChatHearingSystem.DeafLoss)
                    continue;

                perceivedMessage = _chatHearing.Degrade(perceivedMessage, hearingLoss);
            }

            var whisperClearRange = WhisperClearRange;
            var whisperMuffledRange = WhisperMuffledRange;
            var rangeListener = data.RemoteListener ?? listener; // Starlight
            if (TryComp<ChatListenerRangeComponent>(rangeListener, out var rangeComp))
            {
                whisperClearRange = rangeComp.WhisperClearRange;
                whisperMuffledRange = rangeComp.WhisperMuffledRange;
            }

            // Result is the intermediate message derived from the perceived one via obfuscation
            // Wrapped message is the result wrapped in an "x says y" string
            string result, wrappedMessage;
            if (data.Range <= whisperClearRange || data.Observer)
            {
                // Scenario 1: the listener can clearly understand the message
                result = perceivedMessage;
                wrappedMessage = WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", name, result, language, obfuscated);
            }
            else if (_examineSystem.InRangeUnOccluded(data.RemoteSource ?? source, rangeListener, whisperMuffledRange)) // Starlight
            {
                // Scenario 2: if the listener is too far, they only hear fragments of the message
                result = ObfuscateMessageReadability(perceivedMessage);
                wrappedMessage = WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", nameIdentity, result, language, obfuscated);
            }
            else
            {
                // Scenario 3: If listener is too far and has no line of sight, they can't identify the whisperer's identity
                result = ObfuscateMessageReadability(perceivedMessage);
                wrappedMessage = WrapWhisperMessage(source, "chat-manager-entity-whisper-unknown-wrap-message", string.Empty, result, language, obfuscated);
            }

            _chatManager.ChatMessageToOne(ChatChannel.Whisper, result, wrappedMessage, data.RemoteSource ?? source, rangeCheck == MessageRangeCheckResult.HideChat, session.Channel); // Moffstation - Radio Host, hide chat messages from station radio
            // Starlight - End
        }

        var replayWrap = WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", name, message.Text, language); // Starlight-edit: Languages
        _replay.RecordServerMessage(new ChatMessage(ChatChannel.Whisper, message.Text, replayWrap, GetNetEntity(source), null, MessageRangeHideChatForReplay(range), repeatCheckSender: !HasComp<ChatRepeatIgnoreSenderComponent>(source))); // Starlight-edit: Languages, chat stacking

        //Starlight begin
        var ev = customChannel is not null
            ? new EntitySpokeEvent(source, message, languageObfuscatedMessage, true, language, customChannel)
            : new EntitySpokeEvent(source, message, channel, languageObfuscatedMessage, true, language);
        //Starlight end
        RaiseLocalEvent(source, ev, true);
        if (!hideLog)
            if (original == message.Text) // Starlight
            {
                if (name != Name(source))
                    _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Whisper from {source} as {name}: {original}.");
                else
                    _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Whisper from {source}: {original}.");
            }
            else
            {
                if (name != Name(source))
                    _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Whisper from {source} as {name}, original: {original}, transformed: {message}.");
                else
                    _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Whisper from {source}, original: {original}, transformed: {message}.");
            }
    }

    protected override void SendEntityEmote(
        EntityUid source,
        string action,
        ChatTransmitRange range,
        string? nameOverride,
        LanguagePrototype language, // Starlight-edit: Languages
        bool hideLog = false,
        bool checkEmote = true,
        bool ignoreActionBlocker = false,
        NetUserId? author = null
        )
    {
        if (!_actionBlocker.CanEmote(source) && !ignoreActionBlocker)
            return;

        // get the entity's apparent name (if no override provided).
        var ent = Identity.Entity(source, EntityManager);
        string name = FormattedMessage.EscapeText(nameOverride ?? Name(ent));

        // Emotes use Identity.Name, since it doesn't actually involve your voice at all.
        var wrappedMessage = Loc.GetString("chat-manager-entity-me-wrap-message",
            ("entityName", name),
            ("entity", ent),
            ("message", FormattedMessage.RemoveMarkupOrThrow(action)));

        if (checkEmote &&
            !TryEmoteChatInput(source, action))
            return;

        SendInVoiceRange(ChatChannel.Emotes, action, wrappedMessage, obfuscated: "", obfuscatedWrappedMessage: "", source, range, author); // Starlight
        if (!hideLog)
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Emote from {source} as {name}: {action}");
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Emote from {source}: {action}");
    }

    // ReSharper disable once InconsistentNaming
    private void SendLOOC(EntityUid source, ICommonSession player, string message, bool hideChat)
    {
        var name = FormattedMessage.EscapeText(Identity.Name(source, EntityManager));

        if (_adminManager.IsAdmin(player))
        {
            if (!_adminLoocEnabled) return;
        }
        else if (!_loocEnabled) return;

        // If crit player LOOC is disabled, don't send the message at all.
        // Starlight edit Start
        var critCheckEvent = new LoocCritCheckEvent(source);
        RaiseLocalEvent(source, critCheckEvent, true);
        if (!_critLoocEnabled && _mobStateSystem.IsCritical(source) && !critCheckEvent.AllowCritLooc)
            // Starlight edit End
            return;

        var wrappedMessage = Loc.GetString("chat-manager-entity-looc-wrap-message",
            ("entityName", name),
            ("message", FormattedMessage.EscapeText(message)));

        SendInVoiceRange(ChatChannel.LOOC, message, wrappedMessage, // Starlight edit
            obfuscated: string.Empty,
            obfuscatedWrappedMessage: string.Empty, // will be skipped anyway
            source,
            hideChat ? ChatTransmitRange.HideChat : ChatTransmitRange.Normal,
            player.UserId,
            languageOverride: LanguageSystem.Universal); // Starlight

        // Starlight Start: Telephone Looc
        var loocEv = new EntityLoocEvent(source, message);
        RaiseLocalEvent(source, loocEv, true);
        // Starlight End
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"LOOC from {player:Player}: {message}");
    }

    private void SendDeadChat(EntityUid source, ICommonSession player, string message, bool hideChat)
    {
        var clients = GetDeadChatClients();
        var playerName = Name(source);
        string wrappedMessage;
        if (_adminManager.IsAdmin(player))
        {
            wrappedMessage = Loc.GetString("chat-manager-send-admin-dead-chat-wrap-message",
                ("adminChannelName", Loc.GetString("chat-manager-admin-channel-name")),
                ("userName", player.Channel.UserName),
                ("message", FormattedMessage.EscapeText(message)));
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Admin dead chat from {source}: {message}");
        }
        else
        {
            wrappedMessage = Loc.GetString("chat-manager-send-dead-chat-wrap-message",
                ("deadChannelName", Loc.GetString("chat-manager-dead-channel-name")),
                ("playerName", (playerName)),
                ("message", FormattedMessage.EscapeText(message)));
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Dead chat from {source}: {message}");
        }

        _chatManager.ChatMessageToMany(ChatChannel.Dead, message, wrappedMessage, source, hideChat, true, clients.ToList(), author: player.UserId);
    }
    #endregion

    #region Utility

    #region Starlight
    private string WrapAnonymizedMessage(ChatChannel channel, EntityUid source, string content, string unknownName, LanguagePrototype language, string fallback, bool isObfuscated = false) =>
        channel switch
        {
            ChatChannel.Local => WrapPublicMessage(source, unknownName, content, language: language, obfuscated: isObfuscated),
            ChatChannel.Whisper => WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", unknownName, content, language),
            ChatChannel.Emotes => Loc.GetString("chat-manager-entity-me-wrap-message", ("entityName", unknownName), ("entity", source), ("message", content)),
            ChatChannel.LOOC => Loc.GetString("chat-manager-entity-looc-wrap-message", ("entityName", unknownName), ("message", FormattedMessage.EscapeText(content))),
            _ => fallback
        };
    #endregion
    private enum MessageRangeCheckResult
    {
        Disallowed,
        HideChat,
        Full
    }

    /// <summary>
    ///     If hideChat should be set as far as replays are concerned.
    /// </summary>
    private bool MessageRangeHideChatForReplay(ChatTransmitRange range)
    {
        return range == ChatTransmitRange.HideChat;
    }

    /// <summary>
    ///     Checks if a target as returned from GetRecipients should receive the message.
    ///     Keep in mind data.Range is -1 for out of range observers.
    /// </summary>
    private MessageRangeCheckResult MessageRangeCheck(ICommonSession session, ICChatRecipientData data, ChatTransmitRange range)
    {
        var initialResult = MessageRangeCheckResult.Full;
        switch (range)
        {
            case ChatTransmitRange.Normal:
                initialResult = MessageRangeCheckResult.Full;
                break;
            case ChatTransmitRange.GhostRangeLimit:
                initialResult = (data.Observer && data.Range < 0 && !_adminManager.IsAdmin(session)) ? MessageRangeCheckResult.HideChat : MessageRangeCheckResult.Full;
                break;
            case ChatTransmitRange.HideChat:
                initialResult = MessageRangeCheckResult.HideChat;
                break;
            case ChatTransmitRange.NoGhosts:
                initialResult = (data.Observer && !_adminManager.IsAdmin(session)) ? MessageRangeCheckResult.Disallowed : MessageRangeCheckResult.Full;
                break;
        }
        var insistHideChat = data.HideChatOverride ?? false;
        var insistNoHideChat = !(data.HideChatOverride ?? true);
        if (insistHideChat && initialResult == MessageRangeCheckResult.Full)
            return MessageRangeCheckResult.HideChat;
        if (insistNoHideChat && initialResult == MessageRangeCheckResult.HideChat)
            return MessageRangeCheckResult.Full;
        return initialResult;
    }

    /// <summary>
    ///     Sends a chat message to the given players in range of the source entity.
    /// </summary>
    private void SendInVoiceRange(ChatChannel channel, string message, string wrappedMessage, string obfuscated, string obfuscatedWrappedMessage, EntityUid source, ChatTransmitRange range, NetUserId? author = null, LanguagePrototype? languageOverride = null) // Starlight
    {
        // Starlight - Start
        var ignoreLanguage = channel.IsExemptFromLanguages();
        var language = languageOverride ?? _language.GetLanguage(source);
        if (!ignoreLanguage && language.Speech.RequireHands && !_actionBlocker.CanInteract(source, null))
        {
            _popups.PopupEntity(Loc.GetString("chat-manager-language-requires-hands"), source, PopupType.Medium);
            return;
        }
        // Starlight - End
        foreach (var (session, data) in GetRecipients(source, VoiceRange))
        {
            var entRange = MessageRangeCheck(session, data, range);
            if (entRange == MessageRangeCheckResult.Disallowed)
                continue;
            var entHideChat = entRange == MessageRangeCheckResult.HideChat;
            // Starlight - start
            if (session.AttachedEntity is not { Valid: true } playerEntity)
                continue;
            if (channel == ChatChannel.Local &&
                HasComp<IgnoreHumanoidsComponent>(playerEntity) &&
                HasComp<HumanoidAppearanceComponent>(source))
                continue;

            // If the channel does not support languages, or the entity can understand the message, send the original message, otherwise send the obfuscated version
            var displayWrappedMessage = wrappedMessage;
            var displayObfuscatedMessage = obfuscatedWrappedMessage;

            if (HasComp<IgnoreHumanoidsComponent>(playerEntity) && HasComp<HumanoidAppearanceComponent>(source))
            {
                var unknownName = Loc.GetString("ignore-humanoids-unknown-name");
                displayWrappedMessage = WrapAnonymizedMessage(channel, source, message, unknownName, language, wrappedMessage, false);
                displayObfuscatedMessage = WrapAnonymizedMessage(channel, source, obfuscated, unknownName, language, obfuscatedWrappedMessage, true);
            }

            var understood = ignoreLanguage || _language.CanUnderstand(playerEntity, language.ID);
            var heardMessage = understood ? message : obfuscated;
            var heardWrappedMessage = understood ? displayWrappedMessage : displayObfuscatedMessage;

            if (channel == ChatChannel.Local
                && language.Speech.RequireSound
                && !data.Observer
                && !_chatHearing.TryHear(playerEntity, data.RemoteSource ?? source, HearingMedium.Air, ref heardMessage, ref heardWrappedMessage, airListener: data.RemoteListener))
                continue;

            _chatManager.ChatMessageToOne(channel, heardMessage, heardWrappedMessage, data.RemoteSource ?? source, entHideChat, session.Channel, author: author);
            // Starlight - end
        }

        _replay.RecordServerMessage(new ChatMessage(channel, message, wrappedMessage, GetNetEntity(source), null, MessageRangeHideChatForReplay(range), repeatCheckSender: !HasComp<ChatRepeatIgnoreSenderComponent>(source))); // Starlight: chat stacking
    }

    /// <summary>
    ///     Returns true if the given player is 'allowed' to send the given message, false otherwise.
    /// </summary>
    private bool CanSendInGame(string message, IConsoleShell? shell = null, ICommonSession? player = null)
    {
        // Non-players don't have to worry about these restrictions.
        if (player == null)
            return true;

        var mindContainerComponent = player.ContentData()?.Mind;

        if (mindContainerComponent == null)
        {
            shell?.WriteError("You don't have a mind!");
            return false;
        }

        if (player.AttachedEntity is not { Valid: true } _)
        {
            shell?.WriteError("You don't have an entity!");
            return false;
        }

        return !_chatManager.MessageCharacterLimit(player, message);
    }

    // ReSharper disable once InconsistentNaming
    private string SanitizeInGameICMessage(EntityUid source, string message, out string? emoteStr, bool capitalize = true, bool punctuate = false, bool capitalizeTheWordI = true, bool noDisallowedCharacters = true) // Starlight
    {
        var newMessage = SanitizeMessageReplaceWords(message.Trim()).Text; // Starlight

        GetRadioKeycodePrefix(source, newMessage, out newMessage, out var prefix);

        // Sanitize it first as it might change the word order
        _sanitizer.TrySanitizeEmoteShorthands(newMessage, source, out newMessage, out emoteStr);

        if (capitalize)
            newMessage = SanitizeMessageCapital(newMessage);
        if (capitalizeTheWordI)
            newMessage = SanitizeMessageCapitalizeTheWordI(newMessage, "i");
        if (punctuate)
            newMessage = SanitizeMessagePeriod(newMessage);
        if (noDisallowedCharacters) // Starlight
            newMessage = SanitizeMessageOfEvilCharacters(newMessage); // Starlight

        return prefix + newMessage;
    }

    private string SanitizeInGameOOCMessage(string message)
    {
        var newMessage = message.Trim();
        newMessage = FormattedMessage.EscapeText(newMessage);

        return newMessage;
    }

    public SpeechMessage TransformSpeech(EntityUid sender, SpeechMessage message, LanguagePrototype language) // Starlight
    {
        if (!language.Speech.RequireSpeech) // Starlight
            return message; // Do not apply speech accents if there's no speech involved.

        var ev = new TransformSpeechEvent(sender, message);
        RaiseLocalEvent(sender, ev, true);

        return ev.Message;// Starlight
    }

    public bool CheckIgnoreSpeechBlocker(EntityUid sender, bool ignoreBlocker)
    {
        if (ignoreBlocker)
            return ignoreBlocker;

        var ev = new CheckIgnoreSpeechBlockerEvent(sender, ignoreBlocker);
        RaiseLocalEvent(sender, ev, true);

        return ev.IgnoreBlocker;
    }

    private IEnumerable<INetChannel> GetDeadChatClients()
    {
        return Filter.Empty()
            .AddWhereAttachedEntity(HasComp<GhostComponent>)
            .Recipients
            .Union(_adminManager.ActiveAdmins)
            .Select(p => p.Channel);
    }

    private string SanitizeMessagePeriod(string message)
    {
        if (string.IsNullOrEmpty(message))
            return message;
        // Adds a period if the last character is a letter.
        if (char.IsLetter(message[^1]))
            message += ".";
        return message;
    }

    public static readonly ProtoId<ReplacementAccentPrototype> ChatSanitize_Accent = "chatsanitize";

    public SpeechMessage SanitizeMessageReplaceWords(SpeechMessage message) //Starlight
    {
        if (string.IsNullOrEmpty(message.Text)) return message;

        var msg = _wordreplacement.ApplyReplacements(message, ChatSanitize_Accent); //Starlight

        return msg;
    }

    // Starlight - Start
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
    public string WrapWhisperMessage(EntityUid source, LocId defaultWrap, string entityName, string message, LanguagePrototype? language = null, bool? obfuscated = false)
    {
        return WrapMessage(defaultWrap, InGameICChatType.Whisper, source, entityName, message, language, obfuscated);
    }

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
    // Starlight - End

    /// <summary>
    ///     Returns list of players and ranges for all players withing some range. Also returns observers with a range of -1.
    /// </summary>
    private Dictionary<ICommonSession, ICChatRecipientData> GetRecipients(EntityUid source, float voiceGetRange, bool isWhisper = false) // Starlight-edit
    {
        // TODO proper speech occlusion

        var recipients = new Dictionary<ICommonSession, ICChatRecipientData>();
        var ghostHearing = GetEntityQuery<GhostHearingComponent>();
        var xforms = GetEntityQuery<TransformComponent>();

        var transformSource = xforms.GetComponent(source);
        var sourceMapId = transformSource.MapID;
        var sourceCoords = transformSource.Coordinates;

        foreach (var player in _playerManager.Sessions)
        {
            if (player.AttachedEntity is not { Valid: true } playerEntity)
                continue;

            var transformEntity = xforms.GetComponent(playerEntity);

            if (transformEntity.MapID != sourceMapId)
                continue;

            var observer = ghostHearing.HasComponent(playerEntity);

            //Starlight begin | Check what's larger, the passed voice range or, if it exists, the voice range on ChatListenerRangeComponent
            var distanceToCheck = voiceGetRange;
            if(TryComp<ChatListenerRangeComponent>(playerEntity, out var rangeComp))
                if (rangeComp.AllowExtendListenRange)
                {
                    distanceToCheck = isWhisper switch
                    {
                        true when rangeComp.WhisperMuffledRange > distanceToCheck => rangeComp.WhisperMuffledRange,
                        false when rangeComp.VoiceRange > distanceToCheck => rangeComp.VoiceRange,
                        _ => distanceToCheck
                    };
                }
            //Starlight end

            // even if they are a ghost hearer, in some situations we still need the range
            if (sourceCoords.TryDistance(EntityManager, transformEntity.Coordinates, out var distance) && distance < distanceToCheck) // Starlight-edit
            {
                recipients.Add(player, new ICChatRecipientData(distance, observer));
                continue;
            }

            if (observer)
                recipients.Add(player, new ICChatRecipientData(-1, true));
        }

        RaiseLocalEvent(new ExpandICChatRecipientsEvent(source, voiceGetRange, recipients, isWhisper)); // Starlight
        return recipients;
    }

    public readonly record struct ICChatRecipientData(float Range, bool Observer, bool? HideChatOverride = null, EntityUid? RemoteListener = null, EntityUid? RemoteSource = null) // Starlight
    {
    }

    public string ObfuscateMessageReadability(string message, float chance = DefaultObfuscationFactor) // Starlight
    {
        var modifiedMessage = new StringBuilder(message);

        for (var i = 0; i < message.Length; i++)
        {
            if (char.IsWhiteSpace((modifiedMessage[i])))
            {
                continue;
            }

            if (_random.Prob(1 - chance))
            {
                modifiedMessage[i] = '~';
            }
        }

        return modifiedMessage.ToString();
    }

    public string BuildGibberishString(IReadOnlyList<char> charOptions, int length)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < length; i++)
        {
            sb.Append(_random.Pick(charOptions));
        }
        return sb.ToString();
    }

    #endregion
}

/// <summary>
///     This event is raised before chat messages are sent out to clients. This enables some systems to send the chat
///     messages to otherwise out-of view entities (e.g. for multiple viewports from cameras).
/// </summary>
public record ExpandICChatRecipientsEvent(EntityUid Source, float VoiceRange, Dictionary<ICommonSession, ChatSystem.ICChatRecipientData> Recipients, bool IsWhisper = false) // Starlight
{
}

// Starlight Start
/// <summary>
///     Should entity be exempt from crit LOOC restrictions.
/// </summary>
public sealed class LoocCritCheckEvent : EntityEventArgs
{
    public EntityUid Source;
    public bool AllowCritLooc;

    public LoocCritCheckEvent(EntityUid source)
    {
        Source = source;
        AllowCritLooc = false;
    }
}

/// <summary>
///     Raised on an entity when it sends a LOOC message. Used for holopad/telephone relay.
/// </summary>
public sealed class EntityLoocEvent : EntityEventArgs
{
    public readonly EntityUid Source;
    public readonly string Message;

    public EntityLoocEvent(EntityUid source, string message)
    {
        Source = source;
        Message = message;
    }
}
// Starlight End
