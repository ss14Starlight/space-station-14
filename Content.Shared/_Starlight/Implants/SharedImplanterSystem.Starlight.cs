using Content.Shared._Starlight.Implants.Components;
using Content.Shared._Starlight.Revolutionary.Components;
using Content.Shared.Implants.Components;
using Content.Shared.Revolutionary.Components;
using Content.Shared.Tag;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Implants;

public abstract partial class SharedImplanterSystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private TagSystem _tags = default!;

    private static readonly EntProtoId UplinkImplant = "USSPUplinkImplant";
    private static readonly ProtoId<TagPrototype> FragileImplantTag = "FragileImplant";

    private bool IsFragileImplant(EntityUid implant)
        => _tags.HasTag(implant, FragileImplantTag);

    private bool TryTransferImplant(Entity<ImplanterComponent> ent, EntityUid target, EntityUid implant)
    {
        if (ent.Comp.ImplanterSlot.ContainerSlot is not { } slot || !_container.Remove(implant, slot))
            return false;

        var hadImplants = HasComp<ImplantedComponent>(target);
        var container = EnsureComp<ImplantedComponent>(target).ImplantContainer;
        container.OccludesLight = false;
        if (_container.Insert(implant, container))
            return true;

        _container.Insert(implant, slot);
        if (!hadImplants)
            RemComp<ImplantedComponent>(target);

        return false;
    }

    private bool CanUseUplinkImplant(EntityUid user, EntityUid target, EntityUid implant)
    {
        // Ownership and converter links are server-only. Do not expose them to predicting clients.
        if (_net.IsClient || Prototype(implant)?.ID != UplinkImplant.Id)
            return true;

        var isHead = HasComp<HeadRevolutionaryComponent>(user);
        if (!isHead && !HasComp<RevolutionaryComponent>(user))
            return RejectUplink(user, "ussp-implant-unusable");

        if (CheckSameImplant(target, implant))
            return RejectUplink(user, "ussp-implant-duplicate");

        if (user != target && HasComp<HeadRevolutionaryComponent>(target))
            return RejectUplink(user, "ussp-implant-other-head");

        var owner = CompOrNull<USSPUplinkOwnerComponent>(implant)?.OwnerUid;
        var converter = CompOrNull<RevolutionaryConverterComponent>(target)?.ConverterUid;
        if (isHead)
        {
            if (user == target && !HasComp<RevolutionaryComponent>(target))
                return true;

            if (!HasComp<RevolutionaryComponent>(target) ||
                (converter != null && converter != user) ||
                (owner != null ? owner != user : HasUplinkOwner(target, user, false)))
                return RejectUplink(user, "ussp-implant-not-converted");

            return true;
        }

        if (user != target)
            return RejectUplink(user, "ussp-implant-unusable");

        if (converter is not { } head || (owner != null ? owner != head : !HasUplinkOwner(target, head, true)))
            return RejectUplink(user, "ussp-implant-wrong-owner");

        return true;
    }

    private bool HasUplinkOwner(EntityUid target, EntityUid head, bool matching)
    {
        if (!TryComp<ImplantedComponent>(target, out var implants))
            return false;

        foreach (var implant in implants.ImplantContainer.ContainedEntities)
        {
            if (CompOrNull<USSPUplinkOwnerComponent>(implant)?.OwnerUid is { } owner && (owner == head) == matching)
                return true;
        }

        return false;
    }

    private bool RejectUplink(EntityUid user, LocId message)
    {
        _popup.PopupEntity(Loc.GetString(message), user, user);
        return false;
    }
}
