using System.Linq;
using Content.Client._Starlight.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared._Starlight.TacticalVisor;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.TacticalVisor;

public sealed class TacticalVisorRolesWindow : FancyWindow
{
    private readonly BoxContainer _members = new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
        SeparationOverride = 4,
    };
    private readonly List<Label> _names = new();
    private TacticalVisorContact[] _contacts = [];
    private TacticalVisorContact[]? _pendingContacts;
    public event Action<BoundUserInterfaceMessage>? OrderIssued;

    /// <summary>Creates the squad leader's scrollable list of role and fireteam assignments.</summary>
    public TacticalVisorRolesWindow()
    {
        Title = Loc.GetString("tactical-visor-roles-title");
        MinSize = new(310, 110);
        SetSize = new(350, 235);
        var panel = new PanelContainer { StyleClasses = { StarlightStyleClass.InsetPanel }, Margin = new(6) };
        var scroll = new ScrollContainer { HScrollEnabled = false, Margin = new(5) };
        scroll.AddChild(_members);
        panel.AddChild(scroll);
        ContentsContainer.AddChild(panel);
    }

    internal void SetMembers(TacticalVisorContact[] contacts) => _pendingContacts = contacts;

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        // Prediction can restore and replay several orders in one frame. Draw the final roster once.
        if (_pendingContacts is not { } contacts)
            return;

        _pendingContacts = null;

        // Movement and injury update the same snapshot. Keep an open selector while either changes.
        var rebuild = !HasSameRoster(contacts);
        if (rebuild)
            RebuildMembers(contacts);

        for (var i = 0; i < contacts.Length; i++)
        {
            var contact = contacts[i];
            if (!rebuild && contact.Condition == _contacts[i].Condition)
                continue;

            var label = _names[i];
            label.FontColorOverride = TacticalVisorColors.ForName(contact);
            label.ToolTip = Loc.GetString("tactical-visor-role-member-status", ("name", label.Text ?? contact.Name),
                ("condition", contact.Condition.ToString()));
        }
        _contacts = contacts;
    }

    private void RebuildMembers(TacticalVisorContact[] contacts)
    {
        _names.Clear();
        _members.RemoveAllChildren();
        var showTeams = contacts.Any(contact => contact.UsesFireteams);
        MinSize = new(showTeams ? 460 : 310, 110);
        for (var i = 0; i < contacts.Length; i++)
        {
            var contact = contacts[i];
            var name = contacts.Count(c => c.Name == contact.Name) > 1
                ? Loc.GetString("tactical-visor-role-member-slot", ("name", contact.Name), ("slot", i + 1))
                : contact.Name;
            if (contact.Officer != TacticalVisorOfficer.None)
                name = Loc.GetString("tactical-visor-roster-entry", ("role", contact.Officer.GetName()), ("id", name));
            var row = new BoxContainer { SeparationOverride = 8 };
            var color = TacticalVisorColors.ForRole(contact.Role, contact.Fireteam);
            row.AddChild(new PanelContainer { SetWidth = 3, Margin = new(0, 3), PanelOverride = new StyleBoxFlat(color) });
            var label = new Label { Text = name, ClipText = true, HorizontalExpand = true };
            _names.Add(label);
            row.AddChild(label);
            _members.AddChild(row);

            if (showTeams)
                AddFireteam(row, contact);

            if (contact.Leader || contact.Locked)
            {
                row.AddChild(new Label
                {
                    Text = contact.Role.GetName(contact.UsesFireteams),
                    FontColorOverride = color,
                    MinWidth = 130,
                    ToolTip = contact.Locked ? Loc.GetString("tactical-visor-console-locked") : null,
                });
                continue;
            }

            var selector = new OptionButton { MinWidth = 130 };
            foreach (var role in TacticalVisorRoles.Assignable(contact.UsesFireteams))
                selector.AddItem(role.GetName(), (int)role);
            selector.SelectId((int)contact.Role);
            selector.OnItemSelected += args => OrderIssued?.Invoke(new TacticalVisorAssignRoleMessage(contact.Visor, (TacticalVisorRole)args.Id));
            row.AddChild(selector);
        }
    }

    private void AddFireteam(BoxContainer row, TacticalVisorContact contact)
    {
        if (contact.Fireteam == TacticalVisorFireteam.None || contact.Locked)
        {
            row.AddChild(new Label
            {
                MinWidth = 105,
                Text = contact.Fireteam == TacticalVisorFireteam.None ? string.Empty : contact.Fireteam.GetName(),
                ToolTip = contact.Locked ? Loc.GetString("tactical-visor-console-locked") : null,
            });
            return;
        }

        var selector = new OptionButton { MinWidth = 105 };
        selector.AddItem(TacticalVisorFireteam.A.GetName(), (int)TacticalVisorFireteam.A);
        selector.AddItem(TacticalVisorFireteam.B.GetName(), (int)TacticalVisorFireteam.B);
        selector.SelectId((int)contact.Fireteam);
        selector.OnItemSelected += args => OrderIssued?.Invoke(
            new TacticalVisorAssignFireteamMessage(contact.Visor, (TacticalVisorFireteam)args.Id));
        row.AddChild(selector);
    }

    private bool HasSameRoster(TacticalVisorContact[] contacts)
    {
        if (contacts.Length != _contacts.Length)
            return false;

        for (var i = 0; i < contacts.Length; i++)
        {
            var old = _contacts[i];
            var next = contacts[i];
            if (old.Visor != next.Visor || old.Name != next.Name || old.Role != next.Role
                || old.Fireteam != next.Fireteam || old.Locked != next.Locked || old.Officer != next.Officer)
                return false;
        }

        return true;
    }
}
