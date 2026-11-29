using Content.Client.UserInterface.Controls;
using Content.Shared._Starlight.Cyberspace.Contracts;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Starlight.Cyberspace.UI;

/// <summary>
/// Lists the rig's contracts with a progress bar each.
/// </summary>
public sealed class CyberContractsWindow : FancyWindow
{
    private readonly BoxContainer _list;
    private readonly Label _footer;

    public CyberContractsWindow()
    {
        Title = Loc.GetString("cyberspace-contracts-title");
        MinSize = new(420, 300);

        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, Margin = new(8), SeparationOverride = 8 };
        _list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 10 };
        _footer = new Label { FontColorOverride = Color.Gray };

        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        scroll.AddChild(_list);
        root.AddChild(scroll);
        root.AddChild(_footer);
        ContentsContainer.AddChild(root);
    }

    public void Update(CyberContractsBuiState state)
    {
        _list.RemoveAllChildren();

        foreach (var contract in state.Contracts)
        {
            var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
            box.AddChild(new Label
            {
                Text = Loc.GetString("cyberspace-contracts-entry", ("name", contract.Name), ("reward", contract.Reward)),
                FontColorOverride = Color.FromHex("#ff6070"),
            });
            box.AddChild(new RichTextLabel { Text = contract.Description });
            box.AddChild(new ProgressBar
            {
                MinValue = 0f,
                MaxValue = MathF.Max(contract.Goal, 1f),
                Value = contract.Progress,
                MinHeight = 10,
            });
            box.AddChild(new Label
            {
                Text = Loc.GetString("cyberspace-contracts-progress", ("progress", (int) contract.Progress), ("goal", (int) contract.Goal)),
                FontColorOverride = Color.LightGray,
            });
            _list.AddChild(box);
        }

        if (state.Contracts.Count == 0)
            _list.AddChild(new Label { Text = Loc.GetString("cyberspace-contracts-none") });

        _footer.Text = state.EmptySlots > 0
            ? Loc.GetString("cyberspace-contracts-next", ("seconds", state.SecondsToNext), ("completed", state.Completed))
            : Loc.GetString("cyberspace-contracts-full", ("completed", state.Completed));
    }
}
