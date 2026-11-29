using Content.Client.UserInterface.Controls;
using Content.Shared._Starlight.Cyberspace.Hacking;

namespace Content.Client._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    private SimpleRadialMenu? _hackMenu;

    /// <summary>
    /// The server found several hacks for one target: show them in a radial menu at the cursor.
    /// </summary>
    [SubscribeNetworkEvent]
    private void OnHackChoiceRequest(CyberHackChoiceRequestEvent ev)
    {
        _hackMenu?.Close();

        var options = new List<RadialMenuOptionBase>();
        foreach (var id in ev.Hacks)
        {
            if (!_prototype.TryIndex<CyberHackPrototype>(id, out var hack))
                continue;

            var tooltip = Loc.GetString(hack.Name);
            if (hack.DataCost > 0)
                tooltip = Loc.GetString("cyberspace-hack-option-cost", ("hack", tooltip), ("cost", hack.DataCost));

            options.Add(new RadialMenuActionOption<string>(choice => PickHack(ev.Target, choice), hack.ID)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(hack.Icon),
                ToolTip = tooltip,
            });
        }

        if (options.Count == 0)
            return;

        _hackMenu = new SimpleRadialMenu();
        _hackMenu.SetButtons(options);
        _hackMenu.OpenOverMouseScreenPosition();
    }

    private void PickHack(NetEntity target, string hack)
    {
        RaiseNetworkEvent(new CyberHackChoiceMessage(target, hack));
        _hackMenu?.Close();
        _hackMenu = null;
    }
}
