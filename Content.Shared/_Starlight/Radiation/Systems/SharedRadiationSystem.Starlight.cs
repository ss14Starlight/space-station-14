using Content.Shared.Radiation.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Radiation.Systems;

public abstract partial class SharedRadiationSystem
{
    protected virtual void UpdateSource(Entity<RadiationSourceComponent> entity)
    {
    }

    public void ChangeIntensity(Entity<RadiationSourceComponent?> ent, float intensityChange)
    {
        if (!SourceQuery.Resolve(ent, ref ent.Comp, false))
            return;

        SetIntensity(ent, MathF.Max(0f, ent.Comp.Intensity + intensityChange));
    }

    public void SetSlope(Entity<RadiationSourceComponent?> entity, float slope)
    {
        if (!SourceQuery.Resolve(entity, ref entity.Comp, false) || entity.Comp.Slope == slope)
            return;

        entity.Comp.Slope = slope;
        UpdateSource((entity, entity.Comp));
    }
}
