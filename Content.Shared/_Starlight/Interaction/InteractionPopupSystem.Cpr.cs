using Content.Shared._Starlight.Medical.Cpr;
using Content.Shared.Interaction.Components;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Shared.Interaction;

public sealed partial class InteractionPopupSystem
{
    [Dependency] private CprSystem _cprSystem = default!;

    private bool TryHandleCprInteraction(
        InteractionPopupComponent component,
        HandledEntityEventArgs args,
        EntityUid target,
        EntityUid user)
    {
        if (args is not InteractHandEvent || !_cprSystem.TryPerformCompression(user, target))
            return false;

        args.Handled = true;

        if (component.InteractSuccessSound is not { } sound)
            return true;

        if (component.SoundPerceivedByOthers)
        {
            _audio.PlayPredicted(sound, target, user);
            return true;
        }

        if (_netMan.IsClient)
        {
            if (_gameTiming.IsFirstTimePredicted)
                _audio.PlayEntity(sound, Filter.Local(), target, true);
        }
        else
        {
            _audio.PlayEntity(sound, Filter.Empty().FromEntities(target), target, false);
        }

        return true;
    }
}
