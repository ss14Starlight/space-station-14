namespace Content.Shared._Starlight.Utility;

public static class ColorContrastExtensions
{
    /// <summary>
    /// Relative luminance above which black text contrasts better than white.
    /// </summary>
    /// <remarks>
    /// This is where the WCAG contrast ratios of black and white text are equal:
    /// (L + 0.05) / 0.05 = 1.05 / (L + 0.05), so L = sqrt(1.05 * 0.05) - 0.05.
    /// See https://www.w3.org/TR/WCAG21/#dfn-contrast-ratio
    /// </remarks>
    private const float BlackTextLuminance = 0.179f;

    /// <summary>
    /// Returns black or white, whichever is more readable as text on this background. Ignores alpha.
    /// </summary>
    public static Color GetContrastingTextColor(this Color background)
    {
        // Luminance is defined on linear values, not sRGB ones.
        // See https://www.w3.org/TR/WCAG21/#dfn-relative-luminance
        var linear = Color.FromSrgb(background);
        var luminance = (0.2126f * linear.R) + (0.7152f * linear.G) + (0.0722f * linear.B);
        return luminance > BlackTextLuminance ? Color.Black : Color.White;
    }
}
