using Content.Shared._Starlight.Interaction.Components;
using Content.Shared.Verbs;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Interaction;

public sealed partial class SwitchableQuickDrawSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SwitchableQuickDrawComponent,
            GetVerbsEvent<ActivationVerb>>(OnGetVerbs);
    }

    private void OnGetVerbs(EntityUid uid,SwitchableQuickDrawComponent component, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        args.Verbs.Add(new ActivationVerb
        {
            Text = component.ForceQuickDraw
                ? Loc.GetString("quick-draw-switch-extract")
                : Loc.GetString("quick-draw-switch-unequip"),

            Act = () =>
            {
                component.ForceQuickDraw = !component.ForceQuickDraw;
                Dirty(uid, component);
            }
        });
    }
}
