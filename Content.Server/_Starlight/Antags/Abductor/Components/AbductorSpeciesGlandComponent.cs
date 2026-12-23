using Content.Shared.Chat.Prototypes;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Speech;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Antags.Abductor.Components;

[RegisterComponent]
public sealed partial class AbductorSpeciesGlandComponent : Component
{
    public string? OriginalSpecies;

    public MarkingSet? OriginalMarkings;

    public Color? OriginalSkinColor;

    public Color? OriginalEyeColor;

    public bool OriginalEyeGlowing;

    public bool Transformed;

    public SpeechComponent? OriginalSpeech;

    public Dictionary<Sex, ProtoId<EmoteSoundsPrototype>>? OriginalVocalSounds;

    public bool OriginalEmotesCaptured;

    public Dictionary<HumanoidVisualLayers, CustomBaseLayerInfo>? OriginalCustomBaseLayers;

    public TimeSpan OverchargeUntil;

    public TimeSpan NextOverchargeChange;
}
