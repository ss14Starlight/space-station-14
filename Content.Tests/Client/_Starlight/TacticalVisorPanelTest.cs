using System.Numerics;
using Content.Client._Starlight.TacticalVisor;
using Content.Shared._Starlight.TacticalVisor;
using NUnit.Framework;
using Robust.Shared.Maths;

namespace Content.Tests.Client._Starlight;

[TestFixture]
public sealed class TacticalVisorPanelTest
{
    [Test]
    public void OnlyTheScaledHeaderStartsADrag()
    {
        var layout = new TacticalVisorPanel();
        var initial = new UIBox2(200, 150, 500, 300);
        Assert.That(layout.Place(new UIBox2i(100, 50, 900, 650), initial, 1.5f), Is.EqualTo(initial));
        Assert.That(layout.IsHeader(new Vector2(220, 185)), Is.True);
        Assert.That(layout.IsHeader(new Vector2(220, 186)), Is.False);
        Assert.That(layout.IsHeader(new Vector2(199, 160)), Is.False);
    }

    [Test]
    public void DragStaysInsideOffsetViewportWhenRosterAndWindowResize()
    {
        var layout = new TacticalVisorPanel();
        var viewport = new UIBox2i(100, 50, 900, 650);
        var initial = new UIBox2(200, 100, 400, 200);
        layout.Place(viewport, initial, 1);
        layout.Move(new Vector2(-200, 1000));
        Assert.That(layout.Place(viewport, initial, 1), Is.EqualTo(new UIBox2(100, 550, 300, 650)));

        layout.Move(new Vector2(400, 300));
        var larger = new UIBox2(200, 100, 500, 300);
        Assert.That(layout.Place(new UIBox2i(50, 0, 750, 500), larger, 1), Is.EqualTo(new UIBox2(250, 150, 550, 350)));
        layout.Move(new Vector2(1000, -200));
        Assert.That(layout.Place(viewport, initial, 1), Is.EqualTo(new UIBox2(700, 50, 900, 150)));
    }

    [Test]
    public void FireteamNameplatesKeepAlertsWithoutNames()
    {
        var contact = new TacticalVisorContact { Name = "Example", UsesFireteams = true };
        Assert.That(TacticalVisorHudSystem.GetNameplate(contact, null), Is.Null);
        Assert.That(TacticalVisorHudSystem.GetNameplate(contact, "CRIT"), Is.EqualTo("CRIT"));
        Assert.That(TacticalVisorHudSystem.GetNameplate(contact with { UsesFireteams = false }, null), Is.EqualTo("Example"));
    }
}
