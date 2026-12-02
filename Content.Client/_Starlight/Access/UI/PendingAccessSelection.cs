using System.Linq;
using Content.Shared.Access;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Access.UI;

public sealed class PendingAccessSelection
{
    public readonly HashSet<ProtoId<AccessLevelPrototype>> Pending = new();
    public List<ProtoId<AccessGroupPrototype>> ShownGroups = new();
    public ProtoId<AccessGroupPrototype>? ShownSelected;
    public ProtoId<AccessGroupPrototype>? PendingSelected;

    private readonly Dictionary<ProtoId<AccessLevelPrototype>, bool> _unconfirmed = new();
    private string? _lastKey;
    private bool _wasPresent;
    private bool _wasAuthorized;
    private bool _seeded;

    public bool SyncFromServer(IEnumerable<ProtoId<AccessLevelPrototype>>? serverPressed, string? targetKey, bool authorized, bool present = true)
    {
        var changed = !_seeded
            || targetKey != _lastKey
            || authorized != _wasAuthorized
            || (present && !_wasPresent);
        _lastKey = targetKey;
        _wasAuthorized = authorized;
        _wasPresent = present;
        if (!changed)
        {
            if (serverPressed == null)
                return false;
            var server = serverPressed.ToHashSet();
            foreach (var id in _unconfirmed.Keys.ToList())
            {
                if (_unconfirmed[id] == server.Contains(id))
                    _unconfirmed.Remove(id);
            }
            Pending.Clear();
            Pending.UnionWith(server);
            foreach (var (id, pressed) in _unconfirmed)
            {
                if (pressed)
                    Pending.Add(id);
                else
                    Pending.Remove(id);
            }
            return false;
        }
        var replay = !_seeded;
        _seeded = true;
        PendingSelected = null;
        Pending.Clear();
        if (serverPressed != null)
            Pending.UnionWith(serverPressed);
        if (replay)
        {
            foreach (var (id, pressed) in _unconfirmed)
            {
                if (pressed)
                    Pending.Add(id);
                else
                    Pending.Remove(id);
            }
        }
        else
            _unconfirmed.Clear();
        return true;
    }

    public void Toggle(ProtoId<AccessLevelPrototype> id, bool pressed)
    {
        if (pressed)
            Pending.Add(id);
        else
            Pending.Remove(id);
        _unconfirmed[id] = pressed;
    }

    public void MarkUnconfirmed(IEnumerable<ProtoId<AccessLevelPrototype>> ids)
    {
        foreach (var id in ids)
            _unconfirmed[id] = Pending.Contains(id);
    }

    public void ConfirmSelected(ProtoId<AccessGroupPrototype>? serverGroup)
    {
        if (PendingSelected != null && serverGroup == PendingSelected)
            PendingSelected = null;
    }

    public ProtoId<AccessGroupPrototype> ResolveSelected(List<ProtoId<AccessGroupPrototype>> coverage, ProtoId<AccessGroupPrototype>? serverGroup)
    {
        if (PendingSelected.HasValue && coverage.Contains(PendingSelected.Value))
            return PendingSelected.Value;
        PendingSelected = null;
        return serverGroup.HasValue && coverage.Contains(serverGroup.Value)
            ? serverGroup.Value
            : coverage.First();
    }

    public bool CheckGroupsChanged(List<ProtoId<AccessGroupPrototype>> coverage, ProtoId<AccessGroupPrototype>? selected)
    {
        if (ShownGroups.ToHashSet().SetEquals(coverage) && selected == ShownSelected)
            return false;
        ShownGroups = coverage.ToList();
        ShownSelected = selected;
        return true;
    }
}
