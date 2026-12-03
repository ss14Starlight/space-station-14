using Content.Shared._NullLink;
using Content.Shared.Localizations;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Abstract.Conditions;

public sealed partial class NullLinkPlayTimeRequirement : BaseRequirement
{
    [Dependency] private IPrototypeManager _protos = default!;
    [Dependency] private INullLinkPlayTimeManager _playtime = default!;

    [DataField(required: true)] public string Server = "";

    [DataField(required: true)] public string Tracker = "";

    [DataField(required: true)] public TimeSpan Time = TimeSpan.Zero;

    public override bool Check(IEntityManager entManager, ICommonSession? player, IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile, IReadOnlyDictionary<string, TimeSpan>? playTimes, out FormattedMessage reason)
    {
        reason = FormattedMessage.FromUnformatted("Failed to build requirement, this is a bug.");
        if (_protos is null || _playtime is null)
        {
            IoCManager.InjectDependencies(this);
            if (_protos is null || _playtime is null) return false;
        }

        var playtime = _playtime.GetPlayTime(Server, player?.UserId ?? Guid.Empty, Tracker);

        var formattedCurrent = ContentLocalizationManager.FormatPlaytime(playtime); // Starlight
        var formattedRequired = ContentLocalizationManager.FormatPlaytime(Time); // Starlight

        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString(
            "requirements-playtime",
            ("current", formattedCurrent),
            ("required", formattedRequired),
            ("server", Loc.GetString(Server.ToLower().Replace(".","-"))),
            ("tracker", Tracker)
        ));

        return player != null && _playtime.GetPlayTime(Server, player.UserId, Tracker) >= Time;
    }
}
