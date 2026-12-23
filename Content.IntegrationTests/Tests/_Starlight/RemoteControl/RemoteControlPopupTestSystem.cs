#nullable enable
using System.Collections.Generic;
using Content.Shared.Popups;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.RemoteControl;

public sealed class RemoteControlPopupTestSystem : EntitySystem
{
    private readonly List<PopupEntityEvent> _popups = [];

    public PopupEntityEvent? LastPopup { get; private set; }
    public IReadOnlyList<PopupEntityEvent> Popups => _popups;

    public override void Initialize() => SubscribeNetworkEvent<PopupEntityEvent>(OnPopupEntity);

    public void Clear()
    {
        LastPopup = null;
        _popups.Clear();
    }

    private void OnPopupEntity(PopupEntityEvent ev)
    {
        LastPopup = ev;
        _popups.Add(ev);
    }
}
