using Robust.Shared.Serialization;

namespace Content.Shared.Eye
{
    [Flags]
    [FlagsFor(typeof(VisibilityMaskLayer))]
    public enum VisibilityFlags : int
    {
        None = 0,
        Normal = 1 << 0,
        Ghost = 1 << 1, // Observers and revenants.
        Subfloor = 1 << 2, // Pipes, disposal chutes, cables etc. while hidden under tiles. Can be revealed with a t-ray.
        Admin = 1 << 3, // Reserved for admins in stealth mode and admin tools.
        NullSpace = 1 << 5, // 🌟Starlight🌟 - Nullspace Ents, Brighteyes, Revenants, Cosmic Cult.
        Scent = 1 << 6, // 🌟Starlight🌟 - Scent trails, scent system
        MonumentCosmicCult = 1 << 7, // 🌟Starlight🌟 - Cosmic Cult Monument. (Yep only for that!)
        NullSpaceNoGhost = 1 << 8, // 🌟Starlight🌟 - Nullspace but without Ghosts.
        VespuliTrace = 1 << 9, //🌟Starlight🌟 - Vespuli Trace
        Net = 1 << 15, // 32768 🌟Starlight🌟
    }
}
