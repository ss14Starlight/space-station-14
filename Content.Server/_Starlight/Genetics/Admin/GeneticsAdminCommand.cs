using Content.Server.Administration;
using Content.Server.EUI;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Robust.Shared.Console;

namespace Content.Server._Starlight.Genetics.Admin;

/// <summary>
/// Opens the genetics admin tools, optionally showing the genome of an entity.
/// </summary>
[AdminCommand(GeneticsAdminEui.RequiredFlag)]
public sealed partial class GeneticsAdminCommand : LocalizedEntityCommands
{
    [Dependency] private EuiManager _eui = default!;

    public override string Command => "geneticsadmin";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is not { } player)
        {
            shell.WriteError(Loc.GetString("shell-cannot-run-command-from-server"));
            return;
        }

        if (args.Length > 1)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        EntityUid? target = null;
        if (args.Length == 1)
        {
            if (!NetEntity.TryParse(args[0], out var netEntity)
                || !EntityManager.TryGetEntity(netEntity, out target)
                || !EntityManager.HasComponent<GenesComponent>(target))
            {
                shell.WriteError(Loc.GetString("cmd-geneticsadmin-invalid-entity", ("entity", args[0])));
                return;
            }
        }

        _eui.OpenEui(new GeneticsAdminEui(target), player);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args) =>
        args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.Components<GenesComponent>(args[0], EntityManager),
                Loc.GetString("cmd-geneticsadmin-hint-entity"))
            : CompletionResult.Empty;
}
