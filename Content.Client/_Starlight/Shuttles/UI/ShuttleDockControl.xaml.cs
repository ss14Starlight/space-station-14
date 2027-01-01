using Content.Shared.Shuttles.BUIStates;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleDockControl : BaseShuttleControl
{
    private readonly Dictionary<NetEntity, DockPanel> _dockPanels = [];

    private readonly HashSet<DockPanel> _drawnDocks = [];

    /// <summary>
    /// Updates the dock buttons and panels from <see cref="DockState"/>.
    /// </summary>
    public void UpdateDocks()
    {
        var viewedEnt = ViewedDock;
        _viewedState = null;

        HashSet<NetEntity> usedEnts = [];

        var pilotedGrid = EntManager.GetNetEntity(GridEntity);

        if (DockState != null)
        {
            foreach (var (shuttle, docks) in DockState)
            {
                bool isPiloted = shuttle == pilotedGrid;
                foreach (var dock in docks)
                {
                    usedEnts.Add(dock.Entity);
                    if (dock.Entity == viewedEnt)
                        _viewedState = dock;

                    if (!_dockPanels.TryGetValue(dock.Entity, out var panel))
                    {
                        panel = CreateDockPanel(dock);
                        _dockPanels.Add(dock.Entity, panel);
                    }

                    UpdateButton(isPiloted, dock, panel);
                }
            }
        }

        if (usedEnts.Count < _dockPanels.Count)
        {
            List<NetEntity> removedEnts = [];
            foreach (var (ent, panel) in _dockPanels)
            {
                if (usedEnts.Contains(ent))
                    continue;

                RemoveChild(panel.Panel);
                removedEnts.Add(ent);
            }

            foreach (var removedEnt in removedEnts)
            {
                _dockPanels.Remove(removedEnt);
            }
        }
    }

    private void HideDocks()
    {
        foreach (var (dock, panel) in _dockPanels)
        {
            if (_drawnDocks.Contains(panel))
                continue;

            panel.Panel.Visible = false;
        }
    }

    private DockPanel CreateDockPanel(DockingPortState dock)
    {
        var container = new BoxContainer()
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(3),
        };

        var panel = new PanelContainer()
        {
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            PanelOverride = new StyleBoxFlat(new Color(30, 30, 34, 200)),
            Children =
            {
                container,
            }
        };

        var label = new Label()
        {
            Text = dock.Name,
            HorizontalAlignment = HAlignment.Center,
        };

        container.AddChild(label);

        Button button = new()
        {
            HorizontalAlignment = HAlignment.Center,
        };

        container.AddChild(button);

        AddChild(panel);
        panel.Measure(Vector2Helpers.Infinity);

        DockPanel obj = new(panel, button, label, dock);

        button.OnPressed += _ =>
        {
            switch (obj.State)
            {
                case DockButtonState.View:
                    SetViewedDock(obj.Data);
                    break;
                case DockButtonState.Dock:
                    if (ViewedDock == null)
                        return;

                    _nextDockChange = _timing.CurTime + DockChangeCooldown;
                    DockRequest?.Invoke(ViewedDock.Value, obj.Data.Entity);
                    break;
                case DockButtonState.Undock:
                    _nextDockChange = _timing.CurTime + DockChangeCooldown;
                    UndockRequest?.Invoke(obj.Data.Entity);
                    break;
                default: return;
            }
        };

        return obj;
    }

    private void UpdateButton(bool isPilotedShuttle, DockingPortState dock, DockPanel panel)
    {
        panel.Label.Text = dock.Name;
        panel.Data = dock;

        if (isPilotedShuttle)
        {
            panel.Button.Text = Loc.GetString("shuttle-console-view");
            panel.Button.Disabled = false;
            panel.State = DockButtonState.View;
        }
        else if (dock.Connected)
        {
            panel.Button.Text = Loc.GetString("shuttle-console-undock");
            panel.Button.Disabled = false;
            panel.State = DockButtonState.Undock;
        }
        else
        {
            panel.Button.Text = Loc.GetString("shuttle-console-dock");
            panel.State = DockButtonState.Dock;
        }
    }

    private sealed class DockPanel(Control panel, Button button, Label label, DockingPortState state)
    {
        public readonly Control Panel = panel;
        public readonly Button Button = button;
        public readonly Label Label = label;
        public DockingPortState Data = state;
        public DockButtonState State;
    }

    private enum DockButtonState
    {
        View,
        Dock,
        Undock,
    }
}
