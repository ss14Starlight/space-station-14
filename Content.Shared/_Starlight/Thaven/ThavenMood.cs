using System.Text;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Thaven;

/// <summary>
/// A single mood instance a thaven has. Either rolled from a <see cref="ThavenMoodPrototype"/>
/// or written by an admin.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class ThavenMood
{
    /// <summary>
    /// The prototype this mood was created from.
    /// Used for managing conflicts, this does not apply to admin-made moods.
    /// </summary>
    [DataField]
    public ProtoId<ThavenMoodPrototype>? ProtoId;

    /// <summary>
    /// A locale string of the mood name. Gets passed to
    /// <see cref="Loc.GetString"/> with <see cref="MoodVars"/>.
    /// Admin-made moods put raw text here.
    /// </summary>
    [DataField(required: true)]
    public LocId MoodName;

    /// <summary>
    /// A locale string of the mood description. Gets passed to
    /// <see cref="Loc.GetString"/> with <see cref="MoodVars"/>.
    /// Admin-made moods put raw text here.
    /// </summary>
    [DataField(required: true)]
    public LocId MoodDesc;

    /// <summary>
    /// A list of mood IDs that this mood will conflict with.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<ThavenMoodPrototype>> Conflicts = new();

    /// <summary>
    /// Additional words for the <see cref="MoodDesc"/>, for things like random verbs and nouns.
    /// Keys are variable names, values are the rolled dataset values.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<string, string> MoodVars = new();

    public ThavenMood()
    {
    }

    /// <summary>
    /// Creates a mood from a prototype, without any mood vars rolled.
    /// Collections are copied so the prototype never gets modified.
    /// </summary>
    public ThavenMood(ThavenMoodPrototype proto)
    {
        ProtoId = proto.ID;
        MoodName = proto.MoodName;
        MoodDesc = proto.MoodDesc;
        Conflicts = new(proto.Conflicts);
    }

    public string GetLocName()
        => Loc.GetString(MoodName, GetLocArgs());

    public string GetLocDesc()
        => Loc.GetString(MoodDesc, GetLocArgs());

    private (string, object)[] GetLocArgs()
    {
        if (MoodVars.Count == 0)
            return [];

        ThavenMoodPrototype? proto = null;
        if (ProtoId is { } protoId)
            IoCManager.Resolve<IPrototypeManager>().TryIndex(protoId, out proto);

        var loc = IoCManager.Resolve<ILocalizationManager>();
        var args = new (string, object)[MoodVars.Count];
        var i = 0;
        foreach (var (name, value) in MoodVars)
        {
            args[i++] = (name, LocalizeMoodVar(loc, proto, name, value));
        }

        return args;
    }

    /// <summary>
    /// Mood vars are raw dataset values. Looks up an optional translation for them,
    /// keyed as thaven-mood-var-{dataset}-{value} in kebab case.
    /// </summary>
    private static string LocalizeMoodVar(ILocalizationManager loc, ThavenMoodPrototype? proto, string name, string value)
    {
        if (proto is null || !proto.MoodVarDatasets.TryGetValue(name, out var dataset))
            return value;

        return loc.TryGetString($"thaven-mood-var-{ToKebab(dataset.Id)}-{ToKebab(value)}", out var localized)
            ? localized
            : value;
    }

    /// <summary>
    /// Converts "PascalCase" or "free text" into "pascal-case" / "free-text".
    /// </summary>
    private static string ToKebab(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsUpper(c) && i > 0 && char.IsLower(text[i - 1]))
                sb.Append('-');

            var next = char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-';
            if (next == '-' && sb.Length > 0 && sb[^1] == '-')
                continue;

            sb.Append(next);
        }

        return sb.ToString().Trim('-');
    }
}
