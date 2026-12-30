using System.Numerics;
using System.Text;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class IFFConsoleWindow
{
    private const int SignatureHexLength = 6;
    private readonly ButtonGroup _showVesselButtonGroup = new();
    private readonly StyleBoxFlat _signatureSwatch = new();
    private bool _canEditColor;
    private bool _updatingColorControls;
    private Color _signatureColor;

    public event Action<bool>? ShowVessel;
    public event Action<string>? SetColor;

    partial void InitializeIFFSettings()
    {
        ShowVesselOffButton.Group = _showVesselButtonGroup;
        ShowVesselOnButton.Group = _showVesselButtonGroup;
        ShowVesselOnButton.OnPressed += _ => ShowVessel?.Invoke(true);
        ShowVesselOffButton.OnPressed += _ => ShowVessel?.Invoke(false);

        SignatureColorSwatch.PanelOverride = _signatureSwatch;
        ApplyColorButton.OnPressed += _ => ApplySignatureColor();
        SignatureColorLineEdit.OnTextEntered += args =>
        {
            OnSignatureTextChanged(args.Text);
            ApplySignatureColor();
        };
        SignatureColorLineEdit.OnTextChanged += args => OnSignatureTextChanged(args.Text);

        HueField.OnTextChanged += _ => UpdateSliderFromField(HueField, HueSlider);
        SaturationField.OnTextChanged += _ => UpdateSliderFromField(SaturationField, SaturationSlider);
        ValueField.OnTextChanged += _ => UpdateSliderFromField(ValueField, ValueSlider);

        HueSlider.OnValueChanged += _ => UpdateColorFromHsv();
        SaturationSlider.OnValueChanged += _ => UpdateColorFromHsv();
        ValueSlider.OnValueChanged += _ => UpdateColorFromHsv();
    }

    partial void UpdateIFFSettingsState(IFFConsoleBoundUserInterfaceState state)
    {
        var canHideVessel = (state.AllowedFlags & IFFFlags.Hide) != 0;
        ShowVesselOffButton.Disabled = !canHideVessel;
        ShowVesselOnButton.Disabled = !canHideVessel;
        if (canHideVessel)
        {
            ShowVesselOffButton.Pressed = (state.Flags & IFFFlags.Hide) != 0;
            ShowVesselOnButton.Pressed = (state.Flags & IFFFlags.Hide) == 0;
        }

        _canEditColor = state.ColorEditable;
        SignatureColorLineEdit.Editable = _canEditColor;
        SetSignatureColor(state.SignatureColor);
        UpdateApplyButtonState();
    }

    private void ApplySignatureColor()
    {
        if (!_canEditColor)
            return;

        if (SignatureColorLineEdit.Text.Length != SignatureHexLength)
        {
            SignatureColorError.Visible = true;
            return;
        }

        SetColor?.Invoke(_signatureColor.ToHexNoAlpha());
    }

    private void OnSignatureTextChanged(string text)
    {
        var sanitized = SanitizeColorHex(text);
        if (SignatureColorLineEdit.Text != sanitized)
        {
            SignatureColorLineEdit.Text = sanitized;
            SignatureColorLineEdit.CursorPosition = sanitized.Length;
        }

        if (sanitized.Length == SignatureHexLength)
        {
            SetSignatureColor(Color.FromHex($"#{sanitized}"));
            SignatureColorError.Visible = false;
        }

        UpdateApplyButtonState();
    }

    private static string SanitizeColorHex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var result = new StringBuilder(SignatureHexLength);
        foreach (var character in value)
        {
            if (result.Length == SignatureHexLength)
                break;

            if (Uri.IsHexDigit(character))
                result.Append(char.ToUpperInvariant(character));
        }

        return result.ToString();
    }

    private void SetSignatureColor(Color color)
    {
        if (_updatingColorControls)
            return;

        _updatingColorControls = true;
        _signatureColor = color;
        SignatureColorLineEdit.Text = color.ToHexNoAlpha().TrimStart('#');

        var hsv = Color.ToHsv(color);
        ValueSlider.Value = MathF.Round(hsv[2] * 255f);
        if (ValueSlider.Value > 0.001f)
        {
            SaturationSlider.Value = MathF.Round(hsv[1] * 255f);
            if (SaturationSlider.Value > 0.001f &&
                (HueSlider.Value <= 255f - 0.001f || hsv[0] > 0.001f))
            {
                HueSlider.Value = MathF.Round(hsv[0] * 255f);
            }
        }

        HueField.Text = $"{HueSlider.Value:0}";
        SaturationField.Text = $"{SaturationSlider.Value:0}";
        ValueField.Text = $"{ValueSlider.Value:0}";
        _signatureSwatch.BackgroundColor = color;
        _updatingColorControls = false;
        UpdateApplyButtonState();
    }

    private void UpdateColorFromHsv()
    {
        if (_updatingColorControls)
            return;

        var color = Color.FromHsv(new Vector4(
            HueSlider.Value / 255f,
            SaturationSlider.Value / 255f,
            ValueSlider.Value / 255f,
            1f));
        SetSignatureColor(color);
    }

    private void UpdateSliderFromField(LineEdit field, Slider slider)
    {
        if (!int.TryParse(field.Text, out var value))
            return;

        slider.Value = Math.Clamp(value, slider.MinValue, slider.MaxValue);
        UpdateColorFromHsv();
    }

    private void UpdateApplyButtonState()
        => ApplyColorButton.Disabled = !_canEditColor;
}
