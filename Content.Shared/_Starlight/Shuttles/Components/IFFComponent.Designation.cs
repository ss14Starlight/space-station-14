using Content.Shared._Starlight.Shuttles.Components;

namespace Content.Shared._Starlight.Shuttles.Components
{
    public enum IFFDesignation : byte
    {
        Other,
        Ship,
        Station,
    }

    [Flags]
    public enum IFFSortMode : byte
    {
        None = 0,
        Other = 1,
        Ship = 2,
        Station = 4,
    }
}

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.Components
{
    public sealed partial class IFFComponent
    {
        public const float SignatureAlpha = 1f;
        public const float MinSignatureSaturation = 0.8f;
        public const float MinSignatureValue = 0.65f;
        public const float MaxSignatureValue = 0.9f;

        [ViewVariables(VVAccess.ReadWrite), DataField, AutoNetworkedField]
        public IFFDesignation Designation = IFFDesignation.Other;

        public static Color NormalizeSignatureColor(Color color)
        {
            var hsv = Color.ToHsv(color);
            var fallbackHue = Color.ToHsv(IFFColor).X;

            if (hsv.Y < MinSignatureSaturation)
            {
                hsv.X = fallbackHue;
                hsv.Y = MinSignatureSaturation;
            }

            hsv.Y = Math.Clamp(hsv.Y, MinSignatureSaturation, 1f);
            hsv.Z = Math.Clamp(hsv.Z, MinSignatureValue, MaxSignatureValue);
            hsv.W = SignatureAlpha;

            return Color.FromHsv(hsv);
        }
    }
}
