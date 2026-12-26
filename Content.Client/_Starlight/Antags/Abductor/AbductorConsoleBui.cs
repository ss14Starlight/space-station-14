using JetBrains.Annotations;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Utility;
using Robust.Shared.Prototypes;
using static Robust.Client.UserInterface.Control;
using Content.Shared._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.Antags.Abductor.UI;
using Content.Shared._Starlight.Antags.Abductor.Prototypes;

namespace Content.Client._Starlight.Antags.Abductor;

[UsedImplicitly]
public sealed partial class AbductorConsoleBui : BoundUserInterface
{
    [Dependency] private IPrototypeManager _protoManager = default!;

    [ViewVariables]
    private AbductorConsoleWindow? _window;
    [ViewVariables]
    private bool _armorDisabled = false;
    [ViewVariables]
    private bool _armorLocked = false;
    [ViewVariables]
    private AbductorArmorModeType _armorMode = AbductorArmorModeType.Stealth;
    [ViewVariables]
    private int _balance = 0;
    [ViewVariables]
    private ViewType _currentView = ViewType.Teleport;
    public AbductorConsoleBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {

    }
    protected override void Open()
    {
        base.Open();
        UpdateState(State);
    }

    protected override void UpdateState(BoundUserInterfaceState? state)
    {
        if (state is AbductorConsoleBuiState s)
            Update(s);
    }

    private void Update(AbductorConsoleBuiState _)
    {
        TryInitWindow();

        View(_currentView);

        RefreshUI();

        if (!_window!.IsOpen)
            _window.OpenCentered();
    }

    private void TryInitWindow()
    {
        if (_window != null) return;
        _window = new AbductorConsoleWindow();
        _window.OnClose += Close;
        _window.Title = "console";

        _window.TeleportTabButton.OnPressed += _ => View(ViewType.Teleport);

        _window.ExperimentTabButton.OnPressed += _ => View(ViewType.Experiment);

        _window.ArmorControlTabButton.OnPressed += _ => View(ViewType.ArmorControl);

        _window.ShopTabButton.OnPressed += _ => View(ViewType.Shop);

        _window.CombatModeButton.OnPressed += _ => {
            _window.StealthModeButton.Disabled = false;
            _window.CombatModeButton.Disabled = true;
            SendMessage(new AbductorVestModeChangeBuiMsg()
            {
                Mode = AbductorArmorModeType.Combat,
            });
        };

        _window.StealthModeButton.OnPressed += _ => {
            _window.StealthModeButton.Disabled = true;
            _window.CombatModeButton.Disabled = false;
            SendMessage(new AbductorVestModeChangeBuiMsg()
            {
                Mode = AbductorArmorModeType.Stealth,
            });
        };

        if (_armorMode == AbductorArmorModeType.Combat)
        {
            _window.CombatModeButton.Disabled = true;
            _window.StealthModeButton.Disabled = false;
        }
        else
        {
            _window.CombatModeButton.Disabled = false;
            _window.StealthModeButton.Disabled = true;
        }

        _window.LockArmorButton.OnPressed += _ =>
        {
            SendMessage(new AbductorLockBuiMsg());

            _armorLocked = !_armorLocked;

            if (!_armorLocked)
                _window.LockArmorButton.Text = Loc.GetString("abductors-ui-lock-armor");
            else
                _window.LockArmorButton.Text = Loc.GetString("abductors-ui-unlock-armor");
        };

        foreach (var itemPrototype in _protoManager.EnumeratePrototypes<AbductorListingPrototype>())
            AddShopItem(itemPrototype.Name, itemPrototype.Cost, itemPrototype.ProductEntity);
    }

    private void AddShopItem(string itemName, int price, EntProtoId productEntity)
    {
        if (_window == null)
            return;

        var nameLabel = new Label
        {
            Text = Loc.GetString(itemName),
        };

        var priceLabel = new Label
        {
            Text = Loc.GetString("abductor-price", ("price", price)),
        };

        var buyButton = new Button
        {
            Text = Loc.GetString("abductor-buy"),
            HorizontalExpand = true,
        };

        buyButton.OnPressed += _ =>
        {
            if (_balance >= price)
                _balance -= price;

            _window.BalanceLabel.SetMessage(Loc.GetString("abductor-console-balance", ("balance", _balance)));

            SendMessage(new AbductorItemBuyedBuiMsg()
            {
                Item = productEntity,
                Price = price,
            });
        };

        _window.ShopItems.AddChild(nameLabel);
        _window.ShopItems.AddChild(priceLabel);
        _window.ShopItems.AddChild(buyButton);
    }

    private void RefreshUI()
    {
        if (_window == null || State is not AbductorConsoleBuiState state)
            return;

        // teleportTab
        _window.TargetLabel.Children.Clear();

        var padMsg = new FormattedMessage();
        padMsg.AddMarkupOrThrow(Loc.GetString("abductor-pad", ("found", state.AlienPadFound)));
        _window.PadLabel.SetMessage(padMsg);

        var dispencerMsg = new FormattedMessage();
        dispencerMsg.AddMarkupOrThrow(Loc.GetString("abductor-dispencer", ("found", state.DispencerFound)));
        _window.DispencerLabel.SetMessage(dispencerMsg);

        var msg = new FormattedMessage();
        msg.AddMarkupOrThrow(state.Target == null ? Loc.GetString("abductor-target-none") : Loc.GetString("abductor-target", ("name", state.TargetName ?? string.Empty)));
        _window.TeleportButton.Disabled = state.Target == null || !state.AlienPadFound;
        _window.TeleportButton.OnPressed += _ =>
        {
            SendMessage(new AbductorAttractBuiMsg());
            Close();
        };
        _window.TargetLabel.SetMessage(msg, [typeof(ColorTag)]);

        // experiment tab

        var experimentatorMsg = new FormattedMessage();
        experimentatorMsg.AddMarkupOrThrow(Loc.GetString("abductor-experimentator", ("found", state.AlienPadFound)));
        _window.ExperimentatorLabel.SetMessage(experimentatorMsg);

        var victimMsg = new FormattedMessage();
        victimMsg.AddMarkupOrThrow(state.VictimName == null ? Loc.GetString("abductor-victim-none") : Loc.GetString("abductor-victim", ("name", state.VictimName)));
        _window.VictimLabel.SetMessage(victimMsg);

        _window.CompleteExperimentButton.Disabled = state.VictimName == null;
        _window.CompleteExperimentButton.OnPressed += _ =>
        {
            SendMessage(new AbductorCompleteExperimentBuiMsg());
            Close();
        };

        // armor tab
        _armorLocked = state.ArmorLocked;

        if (!_armorLocked)
            _window.LockArmorButton.Text = Loc.GetString("abductors-ui-lock-armor");
        else
            _window.LockArmorButton.Text = Loc.GetString("abductors-ui-unlock-armor");

        _armorDisabled = state.ArmorFound;

        _armorMode = state.CurrentArmorMode;

        if (_armorMode == AbductorArmorModeType.Combat)
        {
            _window.CombatModeButton.Disabled = true;
            _window.StealthModeButton.Disabled = false;
        }
        else
        {
            _window.CombatModeButton.Disabled = false;
            _window.StealthModeButton.Disabled = true;
        }

        UpdateDisabledPanel(_armorDisabled);

        // shop tab

        if (state.CurrentBalance != null)
            _balance = state.CurrentBalance.Value;

        _window.BalanceLabel.SetMessage(Loc.GetString("abductor-console-balance", ("balance", _balance)));
    }

    private void UpdateDisabledPanel(bool disable)
    {
        if (_window == null)
            return;

        if (disable || !_window.ArmorControlTab.Visible)
        {
            _window.DisabledPanel.Visible = false;
            _window.DisabledPanel.MouseFilter = MouseFilterMode.Ignore;
            return;
        }

        _window.DisabledPanel.Visible = true;
        if (_window.DisabledLabel.GetMessage() is null)
        {
            var header = new FormattedMessage();
            header.AddMarkupOrThrow(Loc.GetString("abductor-need-armor-header"));
            _window.DisabledHeaderLabel.SetMessage(header);

            var text = new FormattedMessage();
            text.AddMarkupOrThrow(Loc.GetString("abductor-need-armor-body"));
            _window.DisabledLabel.SetMessage(text);
        }

        _window.DisabledPanel.MouseFilter = MouseFilterMode.Stop;
    }

    private void View(ViewType type)
    {
        if (_window == null)
            return;

        _currentView = type;

        _window.TeleportTabButton.Parent!.Margin = new Thickness(0, 0, 0, 10);

        _window.TeleportTabButton.Disabled = type == ViewType.Teleport;
        _window.ExperimentTabButton.Disabled = type == ViewType.Experiment;
        _window.ArmorControlTabButton.Disabled = type == ViewType.ArmorControl;
        _window.ShopTabButton.Disabled = type == ViewType.Shop;
        _window.TeleportTab.Visible = type == ViewType.Teleport;
        _window.ExperimentTab.Visible = type == ViewType.Experiment;
        _window.ArmorControlTab.Visible = type == ViewType.ArmorControl;
        _window.ShopTab.Visible = type == ViewType.Shop;

        UpdateDisabledPanel(_armorDisabled);
    }

    private enum ViewType
    {
        Teleport,
        Experiment,
        ArmorControl,
        Shop
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            _window?.Dispose();
    }
}
