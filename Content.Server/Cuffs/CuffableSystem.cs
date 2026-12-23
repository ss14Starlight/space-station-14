using Content.Shared.Cuffs;
using Content.Shared.Cuffs.Components;
using JetBrains.Annotations;
using Robust.Shared.GameStates;

namespace Content.Server.Cuffs
{
    [UsedImplicitly]
    public sealed class CuffableSystem : SharedCuffableSystem
    {
        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<CuffableComponent, ComponentGetState>(OnCuffableGetState);
        }

        private void OnCuffableGetState(Entity<CuffableComponent> entity, ref ComponentGetState args)
        {
            // there are 2 approaches i can think of to handle the handcuff overlay on players
            // 1 - make the current RSI the handcuff type that's currently active. all handcuffs on the player will appear the same.
            // 2 - allow for several different player overlays for each different cuff type.
            // approach #2 would be more difficult/time consuming to do and the payoff doesn't make it worth it.
            // right now we're doing approach #1.
            HandcuffComponent? cuffs = null;
            if (TryGetLastCuff((entity, entity.Comp), out var cuff))
                TryComp(cuff, out cuffs);
            // Starlight - start
            var cuffedHandCount = entity.Comp.CuffedHandCount;
            // Odd totals above one have no dedicated RSI state, so use the next lower paired overlay.
            var overlayHandCount = cuffedHandCount > 1 && cuffedHandCount % 2 != 0
                ? cuffedHandCount - 1
                : cuffedHandCount;
            var iconState = $"{cuffs?.BodyIconState}-{overlayHandCount}";

            args.State = new CuffableComponentState(cuffedHandCount,
                entity.Comp.CanStillInteract,
                cuffs?.CuffedRSI,
                iconState,
                cuffs?.Color);
            // Starlight - end
            // the iconstate is formatted as blah-2, blah-4, blah-6, etc.
            // the number corresponds to how many hands are cuffed.
        }
    }
}
