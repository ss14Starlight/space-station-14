using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Starlight.Cutscenes;

public sealed class CutsceneControl : Control
{
    /// <summary>
    /// Share of the frame's width and height that always stays visible. The rest may be cropped so the video fills
    /// the screen: the /tg/ cinematics are square and keep everything important in the middle.
    /// </summary>
    private const float SafeArea = 0.6f;

    private readonly Label? _caption;

    public Texture? Frame;
    public Texture? NextFrame;
    public float Blend;

    public CutsceneControl(bool showVideo)
    {
        MouseFilter = MouseFilterMode.Stop;

        if (showVideo)
            return;

        _caption = new Label
        {
            Text = Loc.GetString("cutscene-disabled-caption"),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            FontColorOverride = Color.Gray,
        };
        AddChild(_caption);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        handle.DrawRect(PixelSizeBox, Color.Black);

        if (_caption != null || Frame == null)
            return;

        var rect = FitRect(PixelSize, Frame.Size);
        handle.DrawTextureRect(Frame, rect);

        if (NextFrame != null && Blend > 0f)
            handle.DrawTextureRect(NextFrame, rect, Color.White.WithAlpha(Blend));
    }

    /// <summary>
    /// Scales the frame to cover the screen, but never so far that less than <see cref="SafeArea"/> of it is visible.
    /// </summary>
    public static UIBox2 FitRect(Vector2 screen, Vector2 frame)
    {
        var contain = MathF.Min(screen.X / frame.X, screen.Y / frame.Y);
        var cover = MathF.Max(screen.X / frame.X, screen.Y / frame.Y);
        var safe = MathF.Min(screen.X / (frame.X * SafeArea), screen.Y / (frame.Y * SafeArea));
        var scale = MathF.Max(contain, MathF.Min(cover, safe));

        var drawn = frame * scale;
        return UIBox2.FromDimensions((screen - drawn) / 2f, drawn);
    }
}
