using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Maths;

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.BUIStates;

public sealed partial class IFFConsoleBoundUserInterfaceState
{
    public Color SignatureColor = IFFComponent.IFFColor;
    public bool ColorEditable;
    public IFFDesignation Designation = IFFDesignation.Other;
    public bool DesignationEditable;
}
