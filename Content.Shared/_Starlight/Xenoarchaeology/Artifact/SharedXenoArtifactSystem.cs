using Content.Shared.Xenoarchaeology.Artifact.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Xenoarchaeology.Artifact;

public abstract partial class SharedXenoArtifactSystem
{
    protected virtual void OnMapInit(Entity<XenoArtifactComponent> ent, ref MapInitEvent args)
        => _actions.AddAction(ent, ent.Comp.SelfActivateAction);

    private void RaiseNodeUnlocked(Entity<XenoArtifactComponent> ent)
    {
        var ev = new ArtifactNodeUnlockedEvent();
        RaiseLocalEvent(ent, ref ev);
    }
}

[ByRefEvent]
public record struct ArtifactNodeUnlockedEvent;
