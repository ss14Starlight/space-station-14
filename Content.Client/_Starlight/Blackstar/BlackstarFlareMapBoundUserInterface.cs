using Content.Shared._Starlight.Blackstar;
using Robust.Client.Audio;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Blackstar;

public sealed partial class BlackstarFlareMapBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IComponentFactory _factory = default!;

    private BlackstarFlareMapWindow? _window;

    protected override void Open()
    {
        base.Open();
        if (_window != null)
            return;

        _window = this.CreateWindow<BlackstarFlareMapWindow>();
        _window.StrikeRequested += SendMessage;

        if (!EntMan.TryGetComponent<BlackstarFlareMapComponent>(Owner, out var map))
            return;

        _window.FlareSelected += () => _audio.PlayGlobal(map.SelectSound, Filter.Local(), false);
        if (_prototypes.Index<EntityPrototype>(map.Carpet).TryComp(out BlackstarRunComponent? run, _factory))
            _window.SetCarpetPreview(run, map.Approach.ToVec());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is BlackstarFlareMapState scan)
            _window?.UpdateScan(scan);
    }
}
