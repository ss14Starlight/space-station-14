using Content.Server.Atmos.EntitySystems;
using Content.Server.Chat.Managers;
using Content.Server.Radio;
using Content.Shared._Starlight.Sound;
using Content.Shared.Chat;
using Content.Shared.Ghost;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server._Starlight.Sound;

/// <summary>
/// How a message reaches the listener's ears.
/// </summary>
public enum HearingMedium : byte
{
    /// <summary>
    /// Speech carried through the air. Needs atmosphere around both the speaker and the listener.
    /// </summary>
    Air,

    /// <summary>
    /// Radio and announcements, played right into the ear or by speakers. Not affected by vacuum.
    /// </summary>
    Device,
}

/// <summary>
/// Degrades the chat messages a listener hears depending on vacuum, concussion and hearing loss.
/// </summary>
public sealed partial class ChatHearingSystem : EntitySystem
{
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private ConcussionSystem _concussion = default!;

    /// <summary>
    /// At this much loss nothing is heard at all.
    /// </summary>
    public const float DeafLoss = 0.9f;

    /// <summary>
    /// Below this much loss the message is heard clearly.
    /// </summary>
    public const float ClearLoss = 0.1f;

    private const float MaxLostLetters = 0.8f;
    private const char LostLetter = '~';

    /// <summary>
    /// How much of a message the listener misses, from 0 (hears it clearly) to 1 (hears nothing).
    /// </summary>
    public float GetLoss(EntityUid listener,
        EntityUid? source,
        HearingMedium medium,
        bool whisper = false,
        EntityUid? airListener = null)
    {
        if (listener == source || HasComp<GhostComponent>(listener))
            return 0f;

        var heard = 1f;

        if (TryComp<HearingLossComponent>(listener, out var loss))
        {
            if (whisper && loss.BlockWhispers)
                return 1f;

            heard *= 1f - Math.Clamp(medium == HearingMedium.Air ? loss.SpeechLoss : loss.DeviceLoss, 0f, 1f);
        }

        heard *= 1f - _concussion.GetCurrent(listener);

        if (medium == HearingMedium.Air)
        {
            var vacuum = GetVacuum(airListener ?? listener);
            if (source != null)
                vacuum = MathF.Max(vacuum, GetVacuum(source.Value));

            heard *= 1f - vacuum;
        }

        return 1f - heard;
    }

    public bool CanHear(EntityUid listener,
        EntityUid? source,
        HearingMedium medium,
        bool whisper = false,
        EntityUid? airListener = null)
        => GetLoss(listener, source, medium, whisper, airListener) < DeafLoss;

    /// <summary>
    /// Applies the listener's hearing to a message and its wrapped form.
    /// </summary>
    public bool TryHear(EntityUid listener,
        EntityUid? source,
        HearingMedium medium,
        ref string message,
        ref string wrappedMessage,
        bool whisper = false,
        EntityUid? airListener = null)
    {
        var loss = GetLoss(listener, source, medium, whisper, airListener);
        if (loss >= DeafLoss)
            return false;

        var degraded = Degrade(message, loss);
        if (ReferenceEquals(degraded, message))
            return true;

        wrappedMessage = ReplaceMessage(wrappedMessage, message, degraded);
        message = degraded;
        return true;
    }

    /// <inheritdoc cref="TryHear(EntityUid, EntityUid?, HearingMedium, ref string, ref string, bool, EntityUid?)"/>
    public bool TryHear(EntityUid listener, EntityUid? source, HearingMedium medium, ref ChatMessage chatMessage)
    {
        var message = chatMessage.Message;
        var wrapped = chatMessage.WrappedMessage;
        if (!TryHear(listener, source, medium, ref message, ref wrapped))
            return false;

        if (ReferenceEquals(message, chatMessage.Message))
            return true;

        chatMessage = new ChatMessage(chatMessage.Channel,
            message,
            wrapped,
            chatMessage.SenderEntity,
            chatMessage.SenderKey,
            chatMessage.HideChat,
            chatMessage.MessageColorOverride,
            chatMessage.AudioPath,
            chatMessage.AudioVolume,
            chatMessage.RepeatCheckSender,
            chatMessage.RepeatChannel)
        {
            Chime = chatMessage.Chime,
            Icon = chatMessage.Icon,
        };
        return true;
    }

    /// <summary>
    /// Applies the listener's hearing to a received radio message. Telepathic and silent languages are always heard.
    /// </summary>
    public bool TryHearRadio(EntityUid listener, in RadioReceiveEvent args, ref ChatMessage chatMessage)
        => args.Language.Speech.RadioChannel is not null
            || !args.Language.Speech.RequireSound
            || TryHear(listener, args.MessageSource, HearingMedium.Device, ref chatMessage);

    /// <summary>
    /// Replaces random letters of the message with <see cref="LostLetter"/>. Markup tags and escaped characters are kept intact.
    /// </summary>
    public string Degrade(string message, float loss)
    {
        if (loss < ClearLoss || message.Length == 0)
            return message;

        var chance = Math.Clamp(loss, 0f, 1f) * MaxLostLetters;
        var chars = message.ToCharArray();
        var inTag = false;
        for (var i = 0; i < chars.Length; i++)
        {
            switch (chars[i])
            {
                case '\\':
                    i++;
                    continue;
                case '[':
                    inTag = true;
                    continue;
                case ']':
                    inTag = false;
                    continue;
            }

            if (!inTag && char.IsLetterOrDigit(chars[i]) && _random.Prob(chance))
                chars[i] = LostLetter;
        }

        return new string(chars);
    }

    /// <summary>
    /// Sends degraded copies of an announcement to everyone in the filter who does not hear it clearly.
    /// </summary>
    public Filter SendImpairedAnnouncement(Filter filter,
        string message,
        Func<string, string> wrap,
        EntityUid source,
        Color? colorOverride)
    {
        var clear = Filter.Empty();
        foreach (var session in filter.Recipients)
        {
            var loss = session.AttachedEntity is { } listener
                ? GetLoss(listener, null, HearingMedium.Device)
                : 0f;

            if (loss < ClearLoss)
            {
                clear.AddPlayer(session);
                continue;
            }

            if (loss >= DeafLoss)
                continue;

            var degraded = Degrade(message, loss);
            _chatManager.ChatMessageToOne(ChatChannel.Radio, degraded, wrap(degraded), source, false, session.Channel, colorOverride);
        }

        return clear;
    }

    private float GetVacuum(EntityUid uid)
    {
        var pressure = TryComp<HearingPressureComponent>(uid, out var hearing)
            ? hearing.Pressure
            : _atmosphere.GetContainingMixture(uid)?.Pressure ?? 0f;

        return Math.Clamp(1f - (pressure / HearingPressureComponent.MuffleStartPressure), 0f, 1f);
    }

    private static string ReplaceMessage(string wrapped, string original, string degraded)
    {
        // Wraps contain the message either escaped or as is, and degrading never touches the characters escaping changes.
        var escaped = FormattedMessage.EscapeText(original);
        var index = wrapped.LastIndexOf(escaped, StringComparison.Ordinal);
        if (index >= 0)
            return string.Concat(wrapped.AsSpan(0, index), FormattedMessage.EscapeText(degraded), wrapped.AsSpan(index + escaped.Length));

        index = wrapped.LastIndexOf(original, StringComparison.Ordinal);
        if (index >= 0)
            return string.Concat(wrapped.AsSpan(0, index), degraded, wrapped.AsSpan(index + original.Length));

        // Never leak the clear text if the wrap does not contain it in a known form.
        return FormattedMessage.EscapeText(degraded);
    }
}
