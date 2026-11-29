using System.Numerics;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Procedural cyberspace visual drawn by a shader instead of a sprite.
/// All data comes from the prototype, so the component is not networked.
/// </summary>
[RegisterComponent]
public sealed partial class CyberVisualComponent : Component
{
    /// <summary>
    /// Shader prototype id. The shader receives color, progress, seed, mode and aspect.
    /// </summary>
    [DataField(required: true)]
    public string Shader = string.Empty;

    /// <summary>
    /// Size of the drawn quad in tiles.
    /// </summary>
    [DataField]
    public Vector2 Size = Vector2.One;

    [DataField]
    public Color Color = Color.White;

    /// <summary>
    /// Seconds for progress to go from 0 to 1. Should match the entity lifetime.
    /// </summary>
    [DataField]
    public float Lifetime = 1f;

    /// <summary>
    /// Shader specific variant, see the shader source.
    /// </summary>
    [DataField]
    public float Mode;

    /// <summary>
    /// Rotate with the entity (projectiles, firewalls). Otherwise the quad always faces the screen.
    /// </summary>
    [DataField]
    public bool Rotate;
}
