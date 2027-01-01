using Content.Shared._Starlight.Revolutionary.Components;
using Robust.Client.GameObjects;

// ReSharper disable once CheckNamespace
namespace Content.Client.Dragon;

public sealed partial class DragonSystem
{
    /// <summary>
    /// Revolutionary supply rifts turn bright red instead of purple when almost charged.
    /// </summary>
    private bool TrySetRevolutionaryRiftColor(EntityUid uid, SpriteComponent? sprite, PointLightComponent? light)
    {
        if (!HasComp<RevolutionaryRiftComponent>(uid))
            return false;

        if (sprite != null)
            _sprite.LayerSetColor((uid, sprite), 0, Color.FromHex("#ff3333"));

        if (light != null)
            _lights.SetColor(uid, Color.FromHex("#cc0000"), light);

        return true;
    }
}
