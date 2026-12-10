using Content.Client.Administration.UI.CustomControls;
using Content.Client.Hands.Systems;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Medical.Body.Part;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared._Starlight.Medical.Surgery;
using Content.Shared.Hands.Components;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Robust.Shared.Containers;
using Robust.Shared.Configuration;
using static Robust.Client.UserInterface.Control;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared._Starlight;

namespace Content.Client._Starlight.Medical.Surgery;
// Based on the RMC14 build.
// https://github.com/RMC-14/RMC-14

[UsedImplicitly]
public sealed partial class SurgeryBui : BoundUserInterface
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _game = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private readonly StarlightEntitySystem _entitySystem;
    private readonly SurgerySystem _system;
    private readonly HandsSystem _hands;
    private readonly SharedContainerSystem _containers;

    [ViewVariables] private SurgeryWindow? _window;

    private EntityUid? _part;
    private (EntityUid Ent, EntProtoId Proto)? _surgery;
    private readonly List<EntProtoId> _previousSurgeries = new();

    public SurgeryBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _system = _entities.System<SurgerySystem>();
        _hands = _entities.System<HandsSystem>();
        _entitySystem = _entities.System<StarlightEntitySystem>();
        _containers = _entities.System<SharedContainerSystem>();

        _hands.OnPlayerItemAdded += OnPlayerItemAdded;
    }
    private void OnPlayerItemAdded(string k1, EntityUid k2)
    {
        if (!_game.IsFirstTimePredicted) return;
        RefreshUI();
    }
    protected override void Open()
    {
        base.Open();
        UpdateState(State);
    }

    protected override void UpdateState(BoundUserInterfaceState? state)
    {
        if (state is SurgeryBuiState s)
            Update(s);
    }

    private void Update(SurgeryBuiState state)
    {
        TryInitWindow();

        _window!.Surgeries.DisposeAllChildren();
        _window.Steps.DisposeAllChildren();
        _window.Parts.DisposeAllChildren();

        View(ViewType.Parts);

        var oldSurgery = _surgery;
        var oldPart = _part;
        _part = null;
        _surgery = null;

        var parts = new List<Entity<BodyPartComponent>>(state.Choices.Keys.Count);
        foreach (var choice in state.Choices.Keys)
        {
            if (_entities.TryGetEntity(choice, out var ent) &&
                _entities.TryGetComponent(ent, out BodyPartComponent? part))
            {
                parts.Add((ent.Value, part));
            }
        }

        parts.Sort((a, b) =>
        {
            static int GetScore(Entity<BodyPartComponent> part)
                => part.Comp.PartType switch
                {
                    BodyPartType.Head => 1,
                    BodyPartType.Torso => 2,
                    BodyPartType.Arm => 3,
                    BodyPartType.Hand => 4,
                    BodyPartType.Leg => 5,
                    BodyPartType.Foot => 6,
                    BodyPartType.Tail => 7,
                    BodyPartType.Other => 8,
                    _ => 0
                };

            return GetScore(a) - GetScore(b);
        });

        foreach (var part in parts)
        {
            var netPart = _entities.GetNetEntity(part.Owner);
            var surgeries = state.Choices[netPart];
            var partName = _entities.GetComponent<MetaDataComponent>(part).EntityName;
            var partButton = new ChoiceControl();

            partButton.Set(partName, null);
            partButton.Button.OnPressed += _ => OnPartPressed(netPart, surgeries);

            _window.Parts.AddChild(partButton);

            foreach (var (surgeryId, suffix, isCompleted) in surgeries)
            {
                if (!_entitySystem.TryGetSingleton(surgeryId, out var surgery) ||
                    !_entities.TryGetComponent(surgery, out SurgeryComponent? surgeryComp))
                {
                    continue;
                }

                if (oldPart == part && oldSurgery?.Proto == surgeryId)
                    OnSurgeryPressed((surgery, surgeryComp), netPart, surgeryId);
            }

            if (oldPart == part && oldSurgery == null)
                OnPartPressed(netPart, surgeries);
        }

        RefreshUI();

        if (!_window.IsOpen)
        {
            _window.OpenCentered();
            SendHintIfEligible();
        }
    }

    private void SendHintIfEligible()
    {
        if (_cfg.GetCVar(StarlightCCVars.SurgeryAltOpenHintSeen)
            || _player.LocalEntity is not { } user
            || !_system.HasOnlyStandInTools(user, out var tool)
            || tool is not { } standIn)
            return;

        _cfg.SetCVar(StarlightCCVars.SurgeryAltOpenHintSeen, true);
        _cfg.SaveToFile();
        SendMessage(new RequestSurgeryAltOpenHintBuiMsg { Tool = _entities.GetNetEntity(standIn) });
    }

    private void TryInitWindow()
    {
        if (_window != null) return;
        _window = new SurgeryWindow();
        _window.OnClose += Close;
        _window.Title = Loc.GetString("surgery-ui-window-title");

        _window.PartsButton.OnPressed += _ =>
        {
            _part = null;
            _surgery = null;
            _previousSurgeries.Clear();
            View(ViewType.Parts);
        };

        _window.SurgeriesButton.OnPressed += _ =>
        {
            _surgery = null;
            _previousSurgeries.Clear();

            if (!_entities.TryGetNetEntity(_part, out var netPart) ||
                State is not SurgeryBuiState s ||
                !s.Choices.TryGetValue(netPart.Value, out var surgeries))
            {
                return;
            }

            OnPartPressed(netPart.Value, surgeries);
        };

        _window.StepsButton.OnPressed += _ =>
        {
            if (!_entities.TryGetNetEntity(_part, out var netPart) ||
                _previousSurgeries.Count == 0)
            {
                return;
            }

            var last = _previousSurgeries[^1];
            _previousSurgeries.RemoveAt(_previousSurgeries.Count - 1);

            if (!_entitySystem.TryGetSingleton(last, out var previousId) ||
                !_entities.TryGetComponent(previousId, out SurgeryComponent? previous))
            {
                return;
            }

            OnSurgeryPressed((previousId, previous), netPart.Value, last);
        };
    }

    private void AddStep(EntProtoId stepId, NetEntity netPart, EntProtoId surgeryId)
    {
        if (_window == null ||
            !_entitySystem.TryGetSingleton(stepId, out var step))
        {
            return;
        }

        var stepName = new FormattedMessage();
        stepName.AddText(_entities.GetComponent<MetaDataComponent>(step).EntityName);

        var stepButton = new SurgeryStepButton { Step = step, TooltipTextSupplier = () => stepName.ToString() };
        stepButton.Button.OnPressed += _ => SendMessage(new SurgeryStepChosenBuiMsg()
        {
            Step = stepId, Part = netPart, Surgery = surgeryId,
        });

        _window.Steps.AddChild(stepButton);
    }

    private string GetSurgeryDisplayName(EntProtoId surgeryId, Entity<SurgeryComponent> surgery, EntityUid part)
    {
        var defaultName = _entities.GetComponent<MetaDataComponent>(surgery).EntityName;
        if (!surgeryId.Id.StartsWith("SurgeryExtract", StringComparison.Ordinal))
            return defaultName;

        var actionEnd = defaultName.IndexOf(' ');
        if (actionEnd < 0)
            return defaultName;

        var action = defaultName[..actionEnd];
        var defaultItemName = defaultName[(actionEnd + 1)..];
        foreach (var stepId in surgery.Comp.Steps)
        {
            if (!_entitySystem.TryGetSingleton(stepId, out var step)
                || !_entities.TryGetComponent(step, out SurgeryStepOrganExtractComponent? extraction)
                || extraction.Slot is not { } slot
                || !_containers.TryGetContainer(part, SharedBodySystem.GetOrganContainerId(slot), out var container))
            {
                continue;
            }

            var (target, _) =
                _system.GetOrganExtractionTarget(extraction, container.ContainedEntities);
            if (target is not { } item
                || !_entities.TryGetComponent(item, out MetaDataComponent? itemMetadata)
                || itemMetadata.EntityName.Length == 0)
            {
                continue;
            }

            if (slot != "cavity"
                && string.Equals(itemMetadata.EntityName, defaultItemName, StringComparison.OrdinalIgnoreCase))
                continue;

            var capitalizedFirstCharacter = char.ToUpperInvariant(itemMetadata.EntityName[0]).ToString();
            var itemName = string.Concat(capitalizedFirstCharacter, itemMetadata.EntityName[1..]);
            return Loc.GetString("surgery-ui-surgery-action-item", ("action", action), ("item", itemName));
        }

        return defaultName;
    }

    private void OnSurgeryPressed(Entity<SurgeryComponent> surgery, NetEntity netPart, EntProtoId surgeryId)
    {
        if (_window == null)
            return;

        _part = _entities.GetEntity(netPart);
        _surgery = (surgery, surgeryId);

        _window.Steps.DisposeAllChildren();

        if (surgery.Comp.Requirement is { } requirementIds)
        {
            foreach (var requirementId in requirementIds)
            {
                if (_entitySystem.TryGetSingleton(requirementId, out var requirement)
                    && _entities.TryGetComponent(_part, out BodyPartComponent? partComp)
                    && partComp.Body is { } Body
                    && _part is { } Part
                    && _system.IsSurgeryValid(Body, Part, requirementId, surgeryId, out _, out _, out _))
                {
                    var label = new ChoiceControl();
                    label.Button.OnPressed += _ =>
                    {
                        _previousSurgeries.Add(surgeryId);

                        if (_entities.TryGetComponent(requirement, out SurgeryComponent? requirementComp))
                            OnSurgeryPressed((requirement, requirementComp), netPart, requirementId);
                    };

                    var msg = new FormattedMessage();
                    var surgeryName = _entities.GetComponent<MetaDataComponent>(requirement).EntityName;
                    msg.AddMarkupOrThrow(
                        $"[bold]{Loc.GetString("surgery-ui-requires", ("surgery", surgeryName))}[/bold]");
                    label.Set(msg, null);

                    _window.Steps.AddChild(label);
                    _window.Steps.AddChild(
                        new HSeparator(Color.FromHex("#4972A1")) { Margin = new Thickness(0, 0, 0, 1) });
                }
            }
        }

        foreach (var stepId in surgery.Comp.Steps)
        {
            AddStep(stepId, netPart, surgeryId);
        }

        View(ViewType.Steps);
        RefreshUI();
    }

    private void OnPartPressed(NetEntity netPart, List<(EntProtoId, string, bool)> surgeryIds)
    {
        if (_window == null)
            return;

        _part = _entities.GetEntity(netPart);

        _window.Surgeries.DisposeAllChildren();

        var surgeries =
            new List<(Entity<SurgeryComponent> Ent, EntProtoId Id, string Name, bool IsCompleted, Texture?)>();
        foreach (var (surgeryId, suffix, isCompleted) in surgeryIds)
        {
            if (!_entitySystem.TryGetSingleton(surgeryId, out var surgery) ||
                !_entities.TryGetComponent(surgery, out SurgeryComponent? surgeryComp))
            {
                continue;
            }

            var texture = _entities.GetComponentOrNull<SpriteComponent>(surgery)?.Icon?.Default;
            var surgeryName = GetSurgeryDisplayName(surgeryId, (surgery, surgeryComp), _part.Value);
            var name = string.IsNullOrEmpty(suffix) ? surgeryName : $"{surgeryName} {suffix}";
            surgeries.Add(((surgery, surgeryComp), surgeryId, name, isCompleted, texture));
        }

        surgeries.Sort((a, b) =>
        {
            var priority = a.Ent.Comp.Priority.CompareTo(b.Ent.Comp.Priority);
            if (priority != 0)
                return priority;

            return string.Compare(a.Name, b.Name, StringComparison.Ordinal);
        });

        foreach (var (Ent, Id, Name, IsCompleted, texture) in surgeries)
        {
            var surgeryButton = new ChoiceControl();

            surgeryButton.Set(Name, texture);
            if (IsCompleted)
                surgeryButton.Button.Modulate = Color.Green;
            surgeryButton.Button.OnPressed += _ => OnSurgeryPressed(Ent, netPart, Id);
            _window.Surgeries.AddChild(surgeryButton);
        }

        RefreshUI();
        View(ViewType.Surgeries);
    }

    internal void RefreshUI()
    {
        if (_window == null ||
            !_entities.HasComponent<SurgeryComponent>(_surgery?.Ent) ||
            !_entities.TryGetComponent(_part, out BodyPartComponent? part))
            return;

        UpdateDisabledPanel();

        var next = _system.GetNextStep(Owner, _part.Value, _surgery.Value.Ent);
        var i = 0;
        foreach (var child in _window.Steps.Children)
        {
            if (child is not SurgeryStepButton stepButton)
                continue;

            var status = StepStatus.Incomplete;
            if (next == null)
                status = StepStatus.Complete;

            else if (next.Value.Surgery.Owner != _surgery.Value.Ent)
                status = StepStatus.Incomplete;

            else if (next.Value.Step == i)
                status = StepStatus.Next;

            else if (i < next.Value.Step)
                status = StepStatus.Complete;

            stepButton.Button.Disabled = status != StepStatus.Next;

            var stepName = new FormattedMessage();
            stepName.AddText(_entities.GetComponent<MetaDataComponent>(stepButton.Step).EntityName);

            var stepDescription = _entities.GetComponent<MetaDataComponent>(stepButton.Step).EntityDescription;
            Func<string> stepTooltip = !string.IsNullOrEmpty(stepDescription) ? (() => stepDescription) : (() => stepName.ToString() ?? "Empty");

            if (status == StepStatus.Complete)
                stepButton.Button.Modulate = Color.Green;
            else if (status == StepStatus.Next)
            {
                stepButton.Button.Modulate = Color.White;
                if (_player.LocalEntity is { } player &&
                    !_system.CanPerformStep(player, Owner, part.PartType, stepButton.Step, false, out var popup, out var reason, out _))
                {
                    stepButton.TooltipTextSupplier = popup != null ? (() => popup) : stepTooltip;
                    stepButton.Button.Disabled = true;

                    switch (reason)
                    {
                        case StepInvalidReason.NeedsOperatingTable:
                            stepName.AddMarkupOrThrow($" [color=red]{Loc.GetString("surgery-ui-step-needs-operating-table")}[/color]");
                            break;
                        case StepInvalidReason.Armor:
                            stepName.AddMarkupOrThrow($" [color=red]{Loc.GetString("surgery-ui-step-armor")}[/color]");
                            break;
                        case StepInvalidReason.MissingTool:
                            stepName.AddMarkupOrThrow($" [color=red]{Loc.GetString("surgery-ui-step-missing-tool")}[/color]");
                            break;
                        case StepInvalidReason.DisabledTool:
                            stepName.AddMarkupOrThrow($" [color=red]{Loc.GetString("surgery-ui-step-disabled-tool")}[/color]");
                            break;
                        case StepInvalidReason.TooHigh:
                            stepName.AddMarkupOrThrow($" [color=red]{Loc.GetString("surgery-ui-step-too-big")}[/color]");
                            break;
                        case StepInvalidReason.NotEnoughReagent:
                            stepName.AddMarkupOrThrow($" [color=red]{Loc.GetString("surgery-ui-step-missing-reagent")}[/color]");
                            break;
                        case StepInvalidReason.MissingLimb:
                            stepName.AddMarkupOrThrow($" [color=red]{Loc.GetString("surgery-ui-step-cant-attach")}[/color]");
                            break;
                    }
                }
                else
                    stepButton.TooltipTextSupplier = stepTooltip;
            }

            var texture = _entities.GetComponentOrNull<SpriteComponent>(stepButton.Step)?.Icon?.Default;
            stepButton.Set(stepName, texture);
            i++;
        }
    }

    private void UpdateDisabledPanel(bool disable = false)
    {
        if (_window == null)
            return;

        if (disable || _system.IsLyingDown(Owner))
        {
            _window.DisabledPanel.Visible = false;
            _window.DisabledPanel.MouseFilter = MouseFilterMode.Ignore;
        }
        else
        {
            _window.DisabledPanel.Visible = true;
            if (_window.DisabledLabel.GetMessage() is null)
            {
                var text = new FormattedMessage();
                text.AddMarkupOrThrow($"[color=red][font size=16]{Loc.GetString("surgery-ui-needs-lying-down")}[/font][/color]");
                _window.DisabledLabel.SetMessage(text);
            }
            _window.DisabledPanel.MouseFilter = MouseFilterMode.Stop;
        }
    }

    private void View(ViewType type)
    {
        if (_window == null)
            return;

        _window.PartsButton.Parent!.Margin = new Thickness(0, 0, 0, 10);

        _window.Parts.Visible = type == ViewType.Parts;
        _window.PartsButton.Disabled = type == ViewType.Parts;

        _window.Surgeries.Visible = type == ViewType.Surgeries;
        _window.SurgeriesButton.Disabled = type != ViewType.Steps;

        _window.Steps.Visible = type == ViewType.Steps;
        _window.StepsButton.Disabled = type != ViewType.Steps || _previousSurgeries.Count == 0;

        if (_entities.TryGetComponent(_part, out MetaDataComponent? partMeta) &&
            _entities.TryGetComponent(_surgery?.Ent, out MetaDataComponent? surgeryMeta))
        {
            _window.Title = Loc.GetString("surgery-ui-window-title-surgery", ("part", partMeta.EntityName),
                ("surgery", surgeryMeta.EntityName));
        }
        else if (partMeta != null)
        {
            _window.Title = Loc.GetString("surgery-ui-window-title-part", ("part", partMeta.EntityName));
        }
        else
        {
            _window.Title = Loc.GetString("surgery-ui-window-title");
        }
    }

    private enum ViewType
    {
        Parts,
        Surgeries,
        Steps
    }

    private enum StepStatus
    {
        Next,
        Complete,
        Incomplete
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            _window?.Dispose();
        _hands.OnPlayerItemAdded -= OnPlayerItemAdded;
    }
}
