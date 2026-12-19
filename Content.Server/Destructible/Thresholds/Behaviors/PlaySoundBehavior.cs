using Content.Shared._Starlight.Audio;
using Robust.Shared.Audio;

namespace Content.Server.Destructible.Thresholds.Behaviors
{
    [Serializable]
    [DataDefinition]
    public sealed partial class PlaySoundBehavior : IThresholdBehavior
    {
        /// <summary>
        ///     Sound played upon destruction.
        /// </summary>
        [DataField("sound", required: true)] public SoundSpecifier Sound { get; set; } = default!;

        public void Execute(EntityUid owner, DestructibleSystem system, EntityUid? cause = null) =>
            system.EntityManager.System<SharedSpatialSoundLimiterSystem>().PlayLimitedSound(owner, Sound); // Starlight
    }
}
