using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.Components;

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.Systems;

public abstract partial class SharedShuttleSystem
{
    #region Starlight
    public bool MatchesSortTags(IFFComponent? component, IFFSortMode sortMode)
    {
        if (sortMode == IFFSortMode.None)
            return false;

        return component?.Designation switch
        {
            IFFDesignation.Station => sortMode.HasFlag(IFFSortMode.Station),
            IFFDesignation.Ship => sortMode.HasFlag(IFFSortMode.Ship),
            _ => sortMode.HasFlag(IFFSortMode.Other),
        };
    }
    #endregion
}
