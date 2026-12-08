using Content.Client._Starlight.Graphics;
using Content.Client._Starlight.Options.UI;
using Content.Shared._Starlight.CCVar;

// ReSharper disable CheckNamespace
namespace Content.Client.Options.UI.Tabs;

public sealed partial class GraphicsTab
{
    [Dependency] private GraphicsQualityManager _graphicsQuality = default!;

    private void AddGraphicsPresetOption()
        => Control.AddOption(new OptionGraphicsPreset(Control, _graphicsQuality, DropDownGraphicsPreset));

    protected override void EnteredTree()
    {
        base.EnteredTree();
        _graphicsQuality.Changed += OnPresetChanged;
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();
        _graphicsQuality.Changed -= OnPresetChanged;
    }

    private void OnPresetChanged()
    {
        Control.ReloadValues();
        UpdateViewportSettingsVisibility();
        UpdateLightingSettingsVisibility();
    }

    private sealed class OptionGraphicsPreset : BaseOption
    {
        private const int AutoId = -1;

        private readonly GraphicsQualityManager _manager;
        private readonly OptionDropDown _dropDown;

        public OptionGraphicsPreset(
            OptionsTabControlRow controller,
            GraphicsQualityManager manager,
            OptionDropDown dropDown)
            : base(controller)
        {
            _manager = manager;
            _dropDown = dropDown;

            var button = dropDown.Button;
            button.AddItem(Loc.GetString("ui-options-graphics-preset-auto"), AutoId);
            button.AddItem(Loc.GetString("ui-options-graphics-preset-low"), (int) GraphicsQualityLevel.Low);
            button.AddItem(Loc.GetString("ui-options-graphics-preset-medium"), (int) GraphicsQualityLevel.Medium);
            button.AddItem(Loc.GetString("ui-options-graphics-preset-high"), (int) GraphicsQualityLevel.High);
            button.AddItem(Loc.GetString("ui-options-graphics-preset-ultra"), (int) GraphicsQualityLevel.Ultra);
            button.AddItem(Loc.GetString("ui-options-graphics-preset-custom"), (int) GraphicsQualityLevel.Custom);
            button.OnItemSelected += args =>
            {
                _resetRequested = false;
                button.SelectId(args.Id);
                ValueChanged();
            };
        }

        private bool _resetRequested;

        private int _currentId => _manager.Auto ? AutoId : (int) _manager.Level;

        public override void LoadValue()
        {
            _resetRequested = false;

            var auto = Loc.GetString("ui-options-graphics-preset-auto");
            if (_manager.Auto && _manager.Level != GraphicsQualityLevel.Custom)
            {
                auto = Loc.GetString("ui-options-graphics-preset-auto-current",
                    ("level", Loc.GetString(LevelLocId(_manager.Level))));
            }

            _dropDown.Button.SetItemText(_dropDown.Button.GetIdx(AutoId), auto);
            _dropDown.Button.SelectId(_currentId);
        }

        public override void SaveValue()
        {
            _resetRequested = false;
            var id = _dropDown.Button.SelectedId;
            if (id == AutoId)
                _manager.EnableAuto();
            else
                _manager.SetLevel((GraphicsQualityLevel) id);
        }

        public override void ResetToDefault()
        {
            _resetRequested = true;
            _dropDown.Button.SelectId(AutoId);
        }

        public override bool IsModified()
            => _resetRequested || _dropDown.Button.SelectedId != _currentId;

        public override bool IsModifiedFromDefault()
            => _dropDown.Button.SelectedId != AutoId;

        private static string LevelLocId(GraphicsQualityLevel level) => level switch
        {
            GraphicsQualityLevel.Low => "ui-options-graphics-preset-low",
            GraphicsQualityLevel.Medium => "ui-options-graphics-preset-medium",
            GraphicsQualityLevel.High => "ui-options-graphics-preset-high",
            GraphicsQualityLevel.Ultra => "ui-options-graphics-preset-ultra",
            _ => "ui-options-graphics-preset-custom",
        };
    }
}
