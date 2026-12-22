// ReSharper disable once CheckNamespace
namespace Content.Shared.Singularity.Components;

public sealed partial class ParticleAcceleratorUIState : IEquatable<ParticleAcceleratorUIState>
{
    public bool Equals(ParticleAcceleratorUIState? other)
    {
        if (other is null)
            return false;

        if (ReferenceEquals(this, other))
            return true;

        return Assembled == other.Assembled
            && Enabled == other.Enabled
            && State == other.State
            && PowerDraw == other.PowerDraw
            && PowerReceive == other.PowerReceive
            && EmitterStarboardExists == other.EmitterStarboardExists
            && EmitterForeExists == other.EmitterForeExists
            && EmitterPortExists == other.EmitterPortExists
            && PowerBoxExists == other.PowerBoxExists
            && FuelChamberExists == other.FuelChamberExists
            && EndCapExists == other.EndCapExists
            && InterfaceBlock == other.InterfaceBlock
            && MaxLevel == other.MaxLevel
            && WirePowerBlock == other.WirePowerBlock;
    }

    public override bool Equals(object? obj)
    {
        return obj is ParticleAcceleratorUIState other && Equals(other);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Assembled);
        hash.Add(Enabled);
        hash.Add(State);
        hash.Add(PowerDraw);
        hash.Add(PowerReceive);
        hash.Add(EmitterStarboardExists);
        hash.Add(EmitterForeExists);
        hash.Add(EmitterPortExists);
        hash.Add(PowerBoxExists);
        hash.Add(FuelChamberExists);
        hash.Add(EndCapExists);
        hash.Add(InterfaceBlock);
        hash.Add(MaxLevel);
        hash.Add(WirePowerBlock);
        return hash.ToHashCode();
    }
}
