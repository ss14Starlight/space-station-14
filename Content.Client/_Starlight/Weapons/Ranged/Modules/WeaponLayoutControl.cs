using System.Linq;
using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Starlight.Weapons.Ranged.Modules;

public sealed class WeaponLayoutControl : Control
{
    public readonly record struct SlotKey(NetEntity Holder, string SlotId);

    /// <summary>
    /// One slot to show. <paramref name="Anchor"/> is the mount point in sprite pixels from the weapon's centre (y up).
    /// </summary>
    public readonly record struct SlotView(SlotKey Key, string Name, Vector2 Anchor, EntityUid? Module, string? ModuleName);

    public event Action<SlotKey>? SlotPressed;

    private const float BoxWidth = 76;
    private const float BoxHeight = 84;
    private const float BoxGap = 10;

    private static readonly Color _lineEmpty = Color.White.WithAlpha(0.25f);
    private static readonly Color _lineFilled = Color.White.WithAlpha(0.6f);
    private static readonly Color _lineSelected = Color.White;

    private readonly SpriteView _view;
    private readonly LineLayer _lines;
    private readonly List<(SlotView Slot, ContainerButton Box)> _slots = [];

    private SlotKey? _selected;

    private float _scale = 5f;
    private Vector2 _gunCenter;

    public WeaponLayoutControl()
    {
        HorizontalExpand = true;
        VerticalExpand = true;
        RectClipContent = true;

        _view = new SpriteView
        {
            OverrideDirection = Direction.South,
            WorldRotation = Angle.Zero,
            Stretch = SpriteView.StretchMode.None,
            MouseFilter = MouseFilterMode.Ignore,
        };
        _lines = new LineLayer(this) { MouseFilter = MouseFilterMode.Ignore };

        AddChild(_view);
        AddChild(_lines);
    }

    public void SetWeapon(EntityUid? weapon, IReadOnlyList<SlotView> slots, SlotKey? selected)
    {
        _view.SetEntity(weapon);
        _selected = selected;

        foreach (var (_, box) in _slots)
        {
            box.Orphan();
        }

        _slots.Clear();

        foreach (var slot in slots)
        {
            var box = BuildBox(slot, slot.Key == selected);
            AddChild(box);
            _slots.Add((slot, box));
        }

        InvalidateArrange();
    }

    private ContainerButton BuildBox(SlotView slot, bool selected)
    {
        var filled = slot.Module != null;
        var button = new ContainerButton
        {
            ToolTip = slot.ModuleName != null
                ? Loc.GetString("weapon-workbench-slot-tooltip", ("slot", slot.Name), ("module", slot.ModuleName))
                : slot.Name,
            MouseFilter = MouseFilterMode.Stop,
        };
        button.OnPressed += _ => SlotPressed?.Invoke(slot.Key);

        var panel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Color.Black.WithAlpha(selected ? 0.75f : 0.55f),
                BorderColor = selected ? _lineSelected : filled ? _lineFilled : _lineEmpty,
                BorderThickness = new Thickness(selected ? 2 : 1),
            },
        };
        button.AddChild(panel);

        var body = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, Margin = new Thickness(2) };
        panel.AddChild(body);

        var iconHolder = new Control { SetSize = new Vector2(BoxWidth - 4, 56) };
        if (slot.Module is { } module)
        {
            var icon = new SpriteView
            {
                OverrideDirection = Direction.South,
                Scale = new Vector2(1.5f, 1.5f),
                HorizontalAlignment = HAlignment.Center,
                VerticalAlignment = VAlignment.Center,
            };
            icon.SetEntity(module);
            iconHolder.AddChild(icon);
        }
        else
        {
            iconHolder.AddChild(new Label
            {
                Text = "+",
                FontColorOverride = _lineEmpty,
                HorizontalAlignment = HAlignment.Center,
                VerticalAlignment = VAlignment.Center,
            });
        }

        body.AddChild(iconHolder);
        body.AddChild(new Label
        {
            Text = slot.Name,
            ClipText = true,
            HorizontalAlignment = HAlignment.Center,
            StyleClasses = { "font-small" },
            FontColorOverride = filled || selected ? Color.White : Color.White.WithAlpha(0.6f),
        });

        return button;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(availableSize);
        }

        return new Vector2(BoxWidth * 5, (BoxHeight * 3) + 64);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        _lines.Arrange(UIBox2.FromDimensions(Vector2.Zero, finalSize));
        _gunCenter = finalSize / 2;

        var boxScale = 1f;
        List<float> positions;
        Vector2 box, radii;
        while (true)
        {
            box = new Vector2(BoxWidth, BoxHeight) * boxScale;
            radii = new Vector2(MathF.Max(1f, (finalSize.X / 2) - (box.X / 2) - 2), MathF.Max(1f, (finalSize.Y / 2) - (box.Y / 2) - 2));
            positions = FitOnEllipse(radii, box, CutAngle());
            if (positions.Count >= _slots.Count || boxScale <= 0.55f)
                break;

            boxScale -= 0.05f;
        }

        if (positions.Count < _slots.Count)
        {
            var cut = CutAngle();
            positions = Enumerable.Range(0, _slots.Count).Select(i => cut + (MathF.Tau * i / _slots.Count)).ToList();
        }

        var assigned = Assign(positions);
        for (var i = 0; i < _slots.Count; i++)
        {
            var angle = assigned[i];
            var center = _gunCenter + new Vector2(radii.X * MathF.Cos(angle), radii.Y * MathF.Sin(angle));
            _slots[i].Box.Arrange(UIBox2.FromDimensions(center - (box / 2), box));
        }

        var inner = new Vector2(finalSize.X - (2 * (box.X + BoxGap)), finalSize.Y - (2 * (box.Y + BoxGap)));
        _scale = MathF.Floor(Math.Clamp(MathF.Min((inner.X - 8) / 64f, (inner.Y - 8) / 32f), 2f, 7f));
        _view.Scale = new Vector2(_scale, _scale);
        _view.Arrange(UIBox2.FromDimensions(Vector2.Zero, finalSize));

        return finalSize;
    }

    private static float DesiredAngle(Vector2 anchor)
        => MathF.Atan2(-anchor.Y / 10f, anchor.X / 24f);

    private float CutAngle()
    {
        if (_slots.Count == 0)
            return MathF.PI / 2;

        var angles = _slots.Select(s => Wrap(DesiredAngle(s.Slot.Anchor))).OrderBy(a => a).ToList();
        var best = 0f;
        var cut = 0f;
        for (var i = 0; i < angles.Count; i++)
        {
            var next = i + 1 < angles.Count ? angles[i + 1] : angles[0] + MathF.Tau;
            if (next - angles[i] > best)
            {
                best = next - angles[i];
                cut = angles[i] + (best / 2);
            }
        }

        return cut;
    }

    private static List<float> FitOnEllipse(Vector2 radii, Vector2 box, float start)
    {
        const int Steps = 720;
        var result = new List<float>();
        Vector2 Point(float angle) => new(radii.X * MathF.Cos(angle), radii.Y * MathF.Sin(angle));
        bool Clear(Vector2 a, Vector2 b) =>
            MathF.Abs(a.X - b.X) >= box.X + BoxGap || MathF.Abs(a.Y - b.Y) >= box.Y + BoxGap;

        var first = Point(start);
        var last = first;
        result.Add(start);
        for (var i = 1; i < Steps; i++)
        {
            var angle = start + (MathF.Tau * i / Steps);
            var point = Point(angle);
            if (!Clear(point, last) || !Clear(point, first))
                continue;

            result.Add(angle);
            last = point;
        }

        return result;
    }

    private float[] Assign(List<float> positions)
    {
        var count = _slots.Count;
        var result = new float[count];
        if (count == 0)
            return result;

        var cut = positions[0];
        var order = Enumerable.Range(0, count)
            .OrderBy(i => Wrap(DesiredAngle(_slots[i].Slot.Anchor) - cut))
            .ToList();

        var k = positions.Count;
        var cost = new float[count + 1, k + 1];
        var took = new bool[count + 1, k + 1];
        for (var i = 1; i <= count; i++)
        {
            cost[i, 0] = float.MaxValue;
        }

        for (var i = 1; i <= count; i++)
        {
            for (var j = 1; j <= k; j++)
            {
                var skip = j > i ? cost[i, j - 1] : float.MaxValue;
                var prev = cost[i - 1, j - 1];
                var take = prev == float.MaxValue
                    ? float.MaxValue
                    : prev + Distance(DesiredAngle(_slots[order[i - 1]].Slot.Anchor), positions[j - 1]);

                took[i, j] = take <= skip;
                cost[i, j] = MathF.Min(take, skip);
            }
        }

        for (int i = count, j = k; i > 0 && j > 0; j--)
        {
            if (!took[i, j])
                continue;

            result[order[i - 1]] = positions[j - 1];
            i--;
        }

        return result;
    }

    private static float Wrap(float angle)
    {
        angle %= MathF.Tau;
        return angle < 0 ? angle + MathF.Tau : angle;
    }

    private static float Distance(float a, float b)
    {
        var d = Wrap(a - b);
        return MathF.Min(d, MathF.Tau - d);
    }

    private Vector2 AnchorPosition(Vector2 anchor, Vector2 center)
        => center + (new Vector2(anchor.X, -anchor.Y) * _scale);

    private sealed class LineLayer(WeaponLayoutControl owner) : Control
    {
        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);

            var center = owner._gunCenter;
            foreach (var (slot, box) in owner._slots)
            {
                var color = slot.Key == owner._selected ? _lineSelected : slot.Module != null ? _lineFilled : _lineEmpty;
                var anchor = owner.AnchorPosition(slot.Anchor, center) * UIScale;
                var boxRect = new UIBox2(box.Position * UIScale, (box.Position + box.Size) * UIScale);
                var end = ClosestPoint(boxRect, anchor);

                handle.DrawLine(anchor, end, color);
                handle.DrawCircle(anchor, 4 * UIScale, color, filled: false);
                if (slot.Module != null)
                    handle.DrawCircle(anchor, 2 * UIScale, color);
            }
        }

        private static Vector2 ClosestPoint(UIBox2 rect, Vector2 point)
            => new(Math.Clamp(point.X, rect.Left, rect.Right), Math.Clamp(point.Y, rect.Top, rect.Bottom));
    }
}
