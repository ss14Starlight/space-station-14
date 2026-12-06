using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Graphics;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Starlight.Explosion;

public sealed class TileField : IDisposable
{
    /// <summary>
    /// Width and height of the patch in tiles. Views larger than this only get the middle part filled.
    /// </summary>
    public const int Size = 128;

    private readonly Rgba32[] _pixels = new Rgba32[Size * Size];
    private OwnedTexture? _texture;

    /// <summary>
    /// The tiles covered right now. The bottom left is inclusive, the top right exclusive.
    /// </summary>
    public Box2i Region { get; private set; }

    /// <summary>
    /// Shader instance owned by this field, so uniforms set for one grid do not leak into another.
    /// </summary>
    public ShaderInstance? Shader;

    public TimeSpan LastUsed;

    /// <summary>
    /// Clears the field and moves it over the given local area of a grid, in tiles.
    /// </summary>
    public void Begin(Box2 localArea)
    {
        var center = localArea.Center;
        var width = Math.Min(Size, (int) MathF.Ceiling(localArea.Width) + 2);
        var height = Math.Min(Size, (int) MathF.Ceiling(localArea.Height) + 2);
        var bottomLeft = new Vector2i((int) MathF.Floor(center.X - (width / 2f)), (int) MathF.Floor(center.Y - (height / 2f)));
        Region = new Box2i(bottomLeft, bottomLeft + new Vector2i(width, height));
        Array.Clear(_pixels);
    }

    public bool Contains(Vector2i tile)
        => tile.X >= Region.Left && tile.X < Region.Right && tile.Y >= Region.Bottom && tile.Y < Region.Top;

    public void Set(Vector2i tile, Rgba32 value)
    {
        if (Contains(tile))
            _pixels[Index(tile)] = value;
    }

    /// <summary>
    /// Keeps the larger of the stored and given value in every channel.
    /// </summary>
    public void Max(Vector2i tile, Rgba32 value)
    {
        if (!Contains(tile))
            return;

        ref var pixel = ref _pixels[Index(tile)];
        pixel = new Rgba32(
            Math.Max(pixel.R, value.R),
            Math.Max(pixel.G, value.G),
            Math.Max(pixel.B, value.B),
            Math.Max(pixel.A, value.A));
    }

    private int Index(Vector2i tile)
        => ((Size - Region.Top + tile.Y) * Size) + (tile.X - Region.Left);

    /// <summary>
    /// Sends the pixels to the GPU and points the shader at them. The field is placed in the world with the given
    /// matrix of its grid, and the view uses the given world bounds.
    /// </summary>
    public void Upload(IClyde clyde, Matrix3x2 gridWorldMatrix, float tileSize, Box2Rotated worldBounds)
    {
        _texture ??= clyde.CreateBlankTexture<Rgba32>(new Vector2i(Size, Size),
            "tile-field",
            new TextureLoadParameters
            {
                SampleParameters = new TextureSampleParameters { Filter = true },
                Srgb = false,
            });

        _texture.SetSubImage<Rgba32>(Vector2i.Zero, new Vector2i(Size, Size), _pixels);

        if (Shader == null)
            return;

        var origin = Vector2.Transform(new Vector2(Region.Left, Region.Top) * tileSize, gridWorldMatrix);
        var axisX = Vector2.TransformNormal(new Vector2(tileSize, 0f), gridWorldMatrix);
        var axisY = Vector2.TransformNormal(new Vector2(0f, -tileSize), gridWorldMatrix);
        worldBounds.GetCorners(out var bottomLeft, out var bottomRight, out _, out var topLeft);

        Shader.SetParameter("FIELD", _texture);
        Shader.SetParameter("fieldOrigin", origin);
        Shader.SetParameter("fieldAxisX", axisX);
        Shader.SetParameter("fieldAxisY", axisY);
        Shader.SetParameter("fieldMin", new Vector2(Region.Left, Region.Top));
        Shader.SetParameter("fieldSize", (float) Size);
        Shader.SetParameter("worldOrigin", bottomLeft);
        Shader.SetParameter("worldAxisX", bottomRight - bottomLeft);
        Shader.SetParameter("worldAxisY", topLeft - bottomLeft);
    }

    public void Dispose()
    {
        _texture?.Dispose();
        _texture = null;
    }
}
