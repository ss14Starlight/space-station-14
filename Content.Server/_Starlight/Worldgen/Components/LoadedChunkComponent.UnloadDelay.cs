// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Components;

public sealed partial class LoadedChunkComponent
{
    [DataField]
    public TimeSpan LoadedOn { get; set; }
}
