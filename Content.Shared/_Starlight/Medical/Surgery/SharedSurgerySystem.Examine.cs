using System.Linq;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Item;
using Content.Shared.Verbs;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Medical.Surgery;

public abstract partial class SharedSurgerySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;

    private static readonly FixedPoint2 BoneGelExamineNeed = FixedPoint2.New(5);

    private static readonly ProtoId<ReagentPrototype> BoneGelReagentId = "BoneGel";

    private void InitializeExamine()
        => SubscribeLocalEvent<ItemComponent, GetVerbsEvent<ExamineVerb>>(OnSurgeryToolExamine);

    private void OnSurgeryToolExamine(EntityUid uid, ItemComponent component, GetVerbsEvent<ExamineVerb> args)
    {
        var tools = AllComps(uid).OfType<ISurgeryToolComponent>().OrderByDescending(t => t.SuccessRate >= 1f).ToList();
        if (tools.Count == 0)
            return;

        var message = new FormattedMessage();
        message.AddMarkupOrThrow(Loc.GetString("surgery-examine-header"));
        message.PushNewline();
        message.PushNewline();
        var first = true;
        foreach (var tool in tools)
        {
            if (!first)
                message.PushNewline();
            if (tool is BoneGelComponent gel)
                message.AddMarkupOrThrow(DescribeBoneGelTool(uid, gel, !first));
            else
                message.AddMarkupOrThrow(DescribeSurgeryTool(tool, !first));
            first = false;
        }

        _examine.AddHoverExamineVerb(args,
            component,
            Loc.GetString("surgery-examine-verb-text"),
            message.ToMarkup(),
            "/Textures/_Starlight/Interface/VerbIcons/scalpel.svg.192dpi.png");
    }

    private string DescribeBoneGelTool(EntityUid uid, BoneGelComponent tool, bool additional)
    {
        var name = Loc.GetString(tool.ToolName);
        string reliability;
        bool standIn;
        if (FindSolutionWith(uid, BoneGelReagentId, BoneGelExamineNeed, out _))
        {
            reliability = Loc.GetString(ReliabilityKey(1f));
            standIn = false;
        }
        else if (TryGetBestBoneGelSubstitute(uid, BoneGelExamineNeed, out _, out var success, out _, out _))
        {
            reliability = Loc.GetString(ReliabilityKey(success));
            standIn = true;
        }
        else
        {
            reliability = Loc.GetString("surgery-examine-no-reagent");
            standIn = tool.SubstituteReagent is not null;
        }

        return FormatSurgeryToolLine(name, reliability, standIn, additional);
    }

    private string DescribeSurgeryTool(ISurgeryToolComponent tool, bool additional)
    {
        var name = Loc.GetString(tool.ToolName);
        var reliability = Loc.GetString(ReliabilityKey(tool.SuccessRate));

        return FormatSurgeryToolLine(name, reliability, tool.SuccessRate < 1f, additional);
    }

    private string FormatSurgeryToolLine(string name, string reliability, bool standIn, bool additional)
    {
        if (standIn)
        {
            return additional
                ? Loc.GetString("surgery-examine-also-standin", ("tool", name), ("reliability", reliability))
                : Loc.GetString("surgery-examine-first-standin", ("tool", name), ("reliability", reliability));
        }

        return additional
            ? Loc.GetString("surgery-examine-also", ("tool", name), ("reliability", reliability))
            : Loc.GetString("surgery-examine-first", ("tool", name), ("reliability", reliability));
    }

    private static string ReliabilityKey(float rate)
    {
        if (rate >= 1f)
            return "surgery-tool-reliability-perfect";
        if (rate >= 0.8f)
            return "surgery-tool-reliability-high";
        if (rate >= 0.6f)
            return "surgery-tool-reliability-moderate";
        if (rate >= 0.4f)
            return "surgery-tool-reliability-low";
        if (rate >= 0.2f)
            return "surgery-tool-reliability-very-low";
        return "surgery-tool-reliability-abysmal";
    }
}
