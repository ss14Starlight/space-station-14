using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared.Database;
using Content.Shared.Verbs;
using Robust.Shared.Player;

namespace Content.Server._Starlight.Genetics.Admin;

/// <summary>
/// Adds the admin verb for editing an entity's genome.
/// </summary>
public sealed partial class GeneticsAdminSystem : EntitySystem
{
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IAdminManager _admin = default!;

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<GenesComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!TryComp<ActorComponent>(args.User, out var actor)) return;

        var player = actor.PlayerSession;
        if (!_admin.HasAdminFlag(player, GeneticsAdminEui.RequiredFlag)) return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("genetics-admin-verb"),
            Message = Loc.GetString("genetics-admin-verb-description"),
            Category = VerbCategory.Debug,
            Act = () => _eui.OpenEui(new GeneticsAdminEui(ent), player),
            Impact = LogImpact.Low,
        });
    }
}
