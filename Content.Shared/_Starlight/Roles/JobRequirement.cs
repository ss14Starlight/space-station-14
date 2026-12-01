using Content.Shared._Starlight.Abstract.Conditions;
using Content.Shared.Players.PlayTimeTracking;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Roles;

public abstract partial class JobRequirement: BaseRequirement
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedPlaytimeManager _playtime = default!;

    public override bool Handle(ICommonSession user)
    {
        var res = base.Handle(user);
        var playtime = _playtime.GetPlayTimes(user);
        return Check(Ent, user, _proto, null, playtime, out _) || res;
    }
}