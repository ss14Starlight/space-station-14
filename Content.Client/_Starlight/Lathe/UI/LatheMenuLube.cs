// ReSharper disable CheckNamespace
using Robust.Shared.Maths;

namespace Content.Client.Lathe.UI;

public sealed partial class LatheMenu
{
    private static readonly Color LubeActiveTint = Color.FromHex("#6FA8DC");

    public void SetLubeStatus(bool supported, bool active, float factor, int printsLeft)
    {
        LubeStatusRow.Visible = supported;
        if (!supported)
            return;

        if (!active)
        {
            LubeIcon.Modulate = Color.Gray;
            LubeLabel.Text = Loc.GetString("lathe-menu-lube-empty");
            return;
        }

        var spedUp = factor < 1f;
        LubeIcon.Modulate = LubeActiveTint;
        var effect = spedUp
            ? Loc.GetString("lathe-menu-lube-effect-faster", ("speed", $"{1f / factor:0.#}"))
            : Loc.GetString("lathe-menu-lube-effect-slower", ("speed", $"{factor:0.#}"));
        LubeLabel.Text = Loc.GetString("lathe-menu-lube-active", ("effect", effect), ("count", printsLeft));
    }
}
