using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Starlight.Cutscenes;

public sealed class CutsceneControl : Control
{
    private readonly Label? _caption;

    public Texture? Frame;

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

        var size = (Vector2) PixelSize;
        var frame = (Vector2) Frame.Size;
        var scale = MathF.Min(size.X / frame.X, size.Y / frame.Y);
        var drawn = frame * scale;
        var topLeft = (size - drawn) / 2f;
        handle.DrawTextureRect(Frame, UIBox2.FromDimensions(topLeft, drawn));
    }
}
