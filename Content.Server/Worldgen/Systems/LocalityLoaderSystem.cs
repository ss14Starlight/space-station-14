using Content.Server.Worldgen.Components;
using Robust.Server.GameObjects;

namespace Content.Server.Worldgen.Systems;

/// <summary>
///     This handles loading in objects based on distance from player, using some metadata on chunks.
/// </summary>
public sealed partial class LocalityLoaderSystem : BaseWorldSystem
{
    [Dependency] private TransformSystem _xformSys = default!;

    [Dependency] private EntityQuery<LoadedChunkComponent> _loadedQuery = default!; // Starlight
    [Dependency] private EntityQuery<WorldControllerComponent> _controllerQuery = default!; // Starlight

    /// <inheritdoc />
    public override void Update(float frameTime)
    {
        var e = EntityQueryEnumerator<LocalityLoaderComponent, TransformComponent>();

        while (e.MoveNext(out var uid, out var loadable, out var xform))
        {
            if (!_controllerQuery.TryGetComponent(xform.MapUid, out var controller)) // Starlight
            {
                RaiseLocalEvent(uid, new LocalStructureLoadedEvent());
                RemCompDeferred<LocalityLoaderComponent>(uid);
                continue;
            }

            var coords = GetChunkCoords(uid, xform);
            var done = false;
            for (var i = -1; i < 2 && !done; i++)
            {
                for (var j = -1; j < 2 && !done; j++)
                {
                    var chunk = GetOrCreateChunk(coords + (i, j), xform.MapUid!.Value, controller);
                    if (!_loadedQuery.TryGetComponent(chunk, out var loaded) || loaded.Loaders is null) // Starlight
                        continue;

                    foreach (var loader in loaded.Loaders)
                    {
                        if (!TryComp(loader, out TransformComponent? loaderXform)) // Starlight
                            continue;

                        if ((_xformSys.GetWorldPosition(loaderXform) - _xformSys.GetWorldPosition(xform)).Length() > loadable.LoadingDistance)
                            continue;

                        RaiseLocalEvent(uid, new LocalStructureLoadedEvent());
                        RemCompDeferred<LocalityLoaderComponent>(uid);
                        done = true;
                        break;
                    }
                }
            }
        }
    }
}

/// <summary>
///     A directed fired on a loadable entity when a local loader enters it's vicinity.
/// </summary>
public record struct LocalStructureLoadedEvent;

