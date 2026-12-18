// ReSharper disable CheckNamespace
using System;
using Content.Shared._Starlight.Audio;
using Content.Shared.Doors.Components;
using Robust.Shared.Audio;

namespace Content.Shared.Doors.Systems;

public abstract partial class SharedDoorSystem
{
    private void PlayClosingSound(EntityUid uid, DoorComponent door, EntityUid? user, bool predicted)
    {
        var sound = door.CloseSound;
        var audioParams = AudioParams.Default.WithVolume(-5);

        if (IsAirlockCloseSound(sound))
        {
            if (sound != null)
            {
                EntityManager.System<SharedSpatialSoundLimiterSystem>()
                    .PlayLimitedSound(uid, sound, audioParams, user, predicted);
            }

            return;
        }

        if (predicted)
            Audio.PlayPredicted(sound, uid, user, audioParams);
        else if (_net.IsServer)
            Audio.PlayPvs(sound, uid, audioParams);
    }

    private static bool IsAirlockCloseSound(SoundSpecifier? sound) =>
        sound is SoundPathSpecifier path && path.Path.ToString().EndsWith("/airlock_close.ogg", StringComparison.OrdinalIgnoreCase);
}
