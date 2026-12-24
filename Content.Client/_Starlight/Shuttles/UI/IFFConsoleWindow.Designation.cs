using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class IFFConsoleWindow
{
    private bool _canEditDesignation;
    private bool _designationOptionsLoaded;
    private bool _suppressDesignationEvent;

    public event Action<IFFDesignation>? SetDesignation;

    partial void InitializeIFFDesignation()
        => DesignationOptionButton.OnItemSelected += args => OnDesignationSelected(args.Id);

    partial void UpdateIFFDesignationState(IFFConsoleBoundUserInterfaceState state)
    {
        _canEditDesignation = state.DesignationEditable;
        EnsureDesignationOptions();
        DesignationOptionButton.Disabled = !_canEditDesignation;
        _suppressDesignationEvent = true;
        DesignationOptionButton.SelectId((int)state.Designation);
        _suppressDesignationEvent = false;
    }

    private void EnsureDesignationOptions()
    {
        if (_designationOptionsLoaded)
            return;

        DesignationOptionButton.Clear();
        DesignationOptionButton.AddItem(Loc.GetString("iff-console-designation-other"), (int)IFFDesignation.Other);
        DesignationOptionButton.AddItem(Loc.GetString("iff-console-designation-ship"), (int)IFFDesignation.Ship);
        DesignationOptionButton.AddItem(Loc.GetString("iff-console-designation-station"), (int)IFFDesignation.Station);
        _designationOptionsLoaded = true;
    }

    private void OnDesignationSelected(int id)
    {
        if (_suppressDesignationEvent || !_canEditDesignation || !Enum.IsDefined(typeof(IFFDesignation), (byte)id))
            return;

        DesignationOptionButton.SelectId(id);
        SetDesignation?.Invoke((IFFDesignation)id);
    }
}
