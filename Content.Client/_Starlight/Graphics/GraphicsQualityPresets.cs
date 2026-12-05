using Content.Shared._Starlight.CCVar;
using Content.Shared.CCVar;
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Client._Starlight.Graphics;

public static class GraphicsQualityPresets
{
    /// <summary>
    /// One option and its value in each preset, ordered as <see cref="GraphicsQualityLevel"/>.
    /// </summary>
    public interface IEntry
    {
        void Apply(IConfigurationManager cfg, GraphicsQualityLevel level);
        bool Matches(IConfigurationManager cfg, GraphicsQualityLevel level);
        bool IsDefault(IConfigurationManager cfg);
        void Subscribe(IConfigurationManager cfg, Action onChanged);
        void Unsubscribe(IConfigurationManager cfg);
    }

    private sealed class Entry<T>(CVarDef<T> cvar, T low, T medium, T high, T ultra) : IEntry
        where T : notnull
    {
        private Action<T>? _handler;

        private T Get(GraphicsQualityLevel level) => level switch
        {
            GraphicsQualityLevel.Low => low,
            GraphicsQualityLevel.Medium => medium,
            GraphicsQualityLevel.High => high,
            _ => ultra,
        };

        public void Apply(IConfigurationManager cfg, GraphicsQualityLevel level)
        {
            cfg.SetCVar(cvar, Get(level));
        }

        public bool Matches(IConfigurationManager cfg, GraphicsQualityLevel level)
        {
            return AreEqual(cfg.GetCVar(cvar), Get(level));
        }

        public bool IsDefault(IConfigurationManager cfg)
        {
            return AreEqual(cfg.GetCVar(cvar), cvar.DefaultValue);
        }

        public void Subscribe(IConfigurationManager cfg, Action onChanged)
        {
            _handler = _ => onChanged();
            cfg.OnValueChanged(cvar, _handler);
        }

        public void Unsubscribe(IConfigurationManager cfg)
        {
            if (_handler == null)
                return;

            cfg.UnsubValueChanged(cvar, _handler);
            _handler = null;
        }

        private static bool AreEqual(T a, T b)
        {
            if (typeof(T) == typeof(float))
                return MathHelper.CloseToPercent((float) (object) a, (float) (object) b);

            return EqualityComparer<T>.Default.Equals(a, b);
        }
    }

    private static Entry<T> E<T>(CVarDef<T> cvar, T low, T medium, T high, T ultra) where T : notnull
        => new(cvar, low, medium, high, ultra);

    public static readonly IReadOnlyList<IEntry> Entries =
    [
        E(CVars.LightResolutionScale, 0.5f, 0.5f, 0.5f, 1f),
        E(CVars.LightSoftShadows, false, true, true, true),
        E(CVars.LightBlur, true, true, true, true),

        E(CCVars.AmbientOcclusion, false, true, true, true),
        E(CCVars.ParallaxLowQuality, true, false, false, false),
        E(CCVars.ParticleQuality, 1, 2, 3, 3),
        E(StarlightCCVars.FootprintVisibility,
            (int) FootprintVisibilityMode.Half,
            (int) FootprintVisibilityMode.All,
            (int) FootprintVisibilityMode.All,
            (int) FootprintVisibilityMode.All),

        E(StarlightCCVars.GlobalIllumination, false, true, true, true),
        E(StarlightCCVars.GlobalIlluminationRays, 4, 6, 8, 12),
        E(StarlightCCVars.GlobalIlluminationResolution, 0.25f, 0.25f, 0.5f, 0.5f),
        E(StarlightCCVars.GlobalIlluminationEmission, false, false, true, true),
        E(StarlightCCVars.GlobalIlluminationStarlight, false, false, true, true),
        E(StarlightCCVars.GlobalIlluminationSurfaceColor, false, false, true, true),

        E(StarlightCCVars.Bloom, false, true, true, true),
        E(StarlightCCVars.NightVision, false, true, true, true),
        E(StarlightCCVars.Vignette, false, true, true, true),
        E(StarlightCCVars.FilmGrain, false, false, true, true),
        E(StarlightCCVars.DustMotes, false, false, true, true),
        E(StarlightCCVars.HeatHaze, false, true, true, true),
        E(StarlightCCVars.FloorGloss, false, false, true, true),
    ];

    public static void Apply(IConfigurationManager cfg, GraphicsQualityLevel level)
    {
        if (level == GraphicsQualityLevel.Custom)
            return;

        foreach (var entry in Entries)
        {
            entry.Apply(cfg, level);
        }
    }

    public static bool Matches(IConfigurationManager cfg, GraphicsQualityLevel level)
    {
        if (level == GraphicsQualityLevel.Custom)
            return true;

        foreach (var entry in Entries)
        {
            if (!entry.Matches(cfg, level))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether every option a preset sets is still at its default value.
    /// </summary>
    public static bool AllDefault(IConfigurationManager cfg)
    {
        foreach (var entry in Entries)
        {
            if (!entry.IsDefault(cfg))
                return false;
        }

        return true;
    }
}
