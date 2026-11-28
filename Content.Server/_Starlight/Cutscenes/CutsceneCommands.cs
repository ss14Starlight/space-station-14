using System.Linq;
using Content.Server.Administration;
using Content.Shared._Starlight.Cutscenes;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Cutscenes;

[AdminCommand(AdminFlags.Fun)]
public sealed partial class PlayCutsceneCommand : LocalizedEntityCommands
{
    [Dependency] private CutsceneSystem _cutscene = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "playcutscene";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        if (!_proto.HasIndex<CutscenePrototype>(args[0]) || !_cutscene.Play(args[0]))
        {
            shell.WriteError(Loc.GetString("cmd-playcutscene-unknown", ("id", args[0])));
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-playcutscene-started", ("id", args[0])));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length != 1)
            return CompletionResult.Empty;

        var options = _proto.EnumeratePrototypes<CutscenePrototype>().Select(p => p.ID).Order();
        return CompletionResult.FromHintOptions(options, Loc.GetString("cmd-playcutscene-hint"));
    }
}

[AdminCommand(AdminFlags.Fun)]
public sealed partial class StopCutsceneCommand : LocalizedEntityCommands
{
    [Dependency] private CutsceneSystem _cutscene = default!;

    public override string Command => "stopcutscene";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        shell.WriteLine(Loc.GetString(_cutscene.Stop() ? "cmd-stopcutscene-stopped" : "cmd-stopcutscene-none"));
    }
}
