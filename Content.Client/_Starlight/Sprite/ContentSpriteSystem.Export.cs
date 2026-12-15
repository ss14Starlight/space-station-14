using System.Numerics;

// ReSharper disable once CheckNamespace
namespace Content.Client.Sprite;

public sealed partial class ContentSpriteSystem
{
    private const float ExportMinPixelsPerTexel = 4f;
    private const int ExportMaxSupersample = 16;

    private static int GetExportSupersample(Vector2 spriteScale)
    {
        var scale = Vector2.Abs(spriteScale);

        if (IsWholeScale(scale.X) && IsWholeScale(scale.Y))
            return 1;

        var minScale = MathF.Min(scale.X, scale.Y);
        if (minScale <= 0f)
            return 1;

        return Math.Clamp((int) MathF.Ceiling(ExportMinPixelsPerTexel / minScale), 1, ExportMaxSupersample);
    }

    private static bool IsWholeScale(float scale)
        => scale >= 1f && MathHelper.CloseTo(scale, MathF.Round(scale), 0.001f);
}
