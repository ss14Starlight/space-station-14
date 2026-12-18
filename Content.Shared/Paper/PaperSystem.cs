using System.Linq;
using System.Text.RegularExpressions;
using Content.Shared._Starlight.Paper;
using Content.Shared.Administration.Logs;
using Content.Shared.UserInterface;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Random.Helpers;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Verbs; // Umbra - Pen signing
using Robust.Shared.Player;
using Robust.Shared.Audio.Systems;
using static Content.Shared.Paper.PaperComponent;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
// Starlight-start
using Content.Shared.Mind;
using Content.Shared.Access.Systems;
using Content.Shared.Inventory;
using Content.Shared._Starlight.Time;
using Content.Shared.Silicons.Borgs.Components;

// Starlight-end

namespace Content.Shared.Paper;

public sealed partial class PaperSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popupSystem = default!;
    [Dependency] private TagSystem _tagSystem = default!;
    [Dependency] private SharedUserInterfaceSystem _uiSystem = default!;
    [Dependency] private MetaDataSystem _metaSystem = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTimeSystem _timeSystem = default!; // Starlight-edit
    [Dependency] private InventorySystem _inventory = default!; // Starlight-edit
    [Dependency] private SharedIdCardSystem _idCard = default!; // Starlight-edit
    [Dependency] private SharedMindSystem _mind = default!; // Starlight-edit

    [Dependency] private EntityQuery<PaperComponent> _paperQuery = default!;

    private static readonly ProtoId<TagPrototype> WriteIgnoreStampsTag = "WriteIgnoreStamps";
    private static readonly ProtoId<TagPrototype> WriteTag = "Write";


    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaperComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<PaperComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<PaperComponent, BeforeActivatableUIOpenEvent>(BeforeUIOpen);
        SubscribeLocalEvent<PaperComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<PaperComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<PaperComponent, PaperInputTextMessage>(OnInputTextMessage);

        SubscribeLocalEvent<RandomPaperContentComponent, MapInitEvent>(OnRandomPaperContentMapInit);

        SubscribeLocalEvent<ActivateOnPaperOpenedComponent, PaperWriteEvent>(OnPaperWrite);

        // Umbra - Signing alt verb event listener.
        SubscribeLocalEvent<PaperComponent, GetVerbsEvent<AlternativeVerb>>(AddSignVerb);
        SubscribeLocalEvent<PaperComponent, PaperSignatureRequestMessage>(OnSignatureRequest); // Starlight-edit
        SubscribeLocalEvent<PaperComponent, PaperDateTimeRequestMessage>(OnDateTimeRequest); // Starlight-edit

    }

    private void OnMapInit(Entity<PaperComponent> entity, ref MapInitEvent args)
    {
        if (!string.IsNullOrEmpty(entity.Comp.Content))
        {
            SetContent(entity, Loc.GetString(entity.Comp.Content));
        }
    }

    private void OnInit(Entity<PaperComponent> entity, ref ComponentInit args)
    {
        entity.Comp.Mode = PaperAction.Read;
        UpdateUserInterface(entity);

        if (TryComp<AppearanceComponent>(entity, out var appearance))
        {
            if (entity.Comp.Content != "")
                _appearance.SetData(entity, PaperVisuals.Status, PaperStatus.Written, appearance);

            if (entity.Comp.StampState != null)
                _appearance.SetData(entity, PaperVisuals.Stamp, entity.Comp.StampState, appearance);
        }
    }

    private void BeforeUIOpen(Entity<PaperComponent> entity, ref BeforeActivatableUIOpenEvent args)
    {
        entity.Comp.Mode = PaperAction.Read;
        UpdateUserInterface(entity);
    }

    private void OnExamined(Entity<PaperComponent> entity, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(PaperComponent)))
        {
            if (entity.Comp.Content != "")
            {
                args.PushMarkup(
                    Loc.GetString(
                        "paper-component-examine-detail-has-words",
                        ("paper", entity)
                    )
                );
            }

            if (entity.Comp.StampedBy.Count > 0)
            {
                // Umbra: Separate into stamps and signatures.
                var stamps = entity.Comp.StampedBy.FindAll(s => s.Type == StampType.RubberStamp);
                var signatures = entity.Comp.StampedBy.FindAll(s => s.Type == StampType.Signature);

                // Umbra: If we have stamps, render them.
                if (stamps.Count > 0)
                {
                    var joined = string.Join(", ", stamps.Select(s => Loc.GetString(s.StampedName)));
                    args.PushMarkup(
                        Loc.GetString(
                            "paper-component-examine-detail-stamped-by",
                            ("paper", entity),
                            ("stamps", joined)
                        )
                    );
                }

                // Umbra: Ditto for signatures.
                if (signatures.Count > 0)
                {
                    var joined = string.Join(", ", signatures.Select(s => s.StampedName));
                    args.PushMarkup(
                        Loc.GetString(
                            "paper-component-examine-detail-signed-by",
                            ("paper", entity),
                            ("stamps", joined)
                        )
                    );
                }
            }
        }
    }

    private void OnInteractUsing(Entity<PaperComponent> entity, ref InteractUsingEvent args)
    {
        // only allow editing if there are no stamps or when using a cyberpen
        var editable = entity.Comp.StampedBy.Count == 0 || _tagSystem.HasTag(args.Used, WriteIgnoreStampsTag);
        if (_tagSystem.HasTag(args.Used, WriteTag))
        {
            if (editable)
            {
                if (entity.Comp.EditingDisabled)
                {
                    var paperEditingDisabledMessage = Loc.GetString("paper-tamper-proof-modified-message");
                    _popupSystem.PopupClient(paperEditingDisabledMessage, entity, args.User);

                    args.Handled = true;
                    return;
                }

                var ev = new PaperWriteAttemptEvent(entity.Owner, args.User); // starlight
                RaiseLocalEvent(args.User, ref ev);
                RaiseLocalEvent(entity.Owner, ref ev); // starlight
                if (ev.Cancelled)
                {
                    if (ev.FailReason is not null)
                    {
                        var fileWriteMessage = Loc.GetString(ev.FailReason);
                        _popupSystem.PopupClient(fileWriteMessage, entity.Owner, args.User);
                    }

                    args.Handled = true;
                    return;
                }

                var writeEvent = new PaperWriteEvent(args.User, entity);
                RaiseLocalEvent(args.Used, ref writeEvent);

                entity.Comp.Mode = PaperAction.Write;
                _uiSystem.OpenUi(entity.Owner, PaperUiKey.Key, args.User);
                UpdateUserInterface(entity);
            }
            args.Handled = true;
            return;
        }

        // If a stamp, attempt to stamp paper
        if (TryComp<StampComponent>(args.Used, out var stampComp) &&
            TryStamp(entity, GetStampInfo(stampComp), stampComp.StampState))
        {
            // successfully stamped, play popup
            var stampPaperOtherMessage = Loc.GetString("paper-component-action-stamp-paper-other",
                ("user", args.User),
                ("target", args.Target),
                ("stamp", args.Used));

            _popupSystem.PopupEntity(stampPaperOtherMessage,
                args.User,
                Filter.PvsExcept(args.User, entityManager: EntityManager),
                true);
            var stampPaperSelfMessage = Loc.GetString("paper-component-action-stamp-paper-self",
                ("target", args.Target),
                ("stamp", args.Used));
            _popupSystem.PopupClient(stampPaperSelfMessage, args.User, args.User);

            _audio.PlayPredicted(stampComp.Sound, entity, args.User);

            UpdateUserInterface(entity);
        }
    }

    private static StampDisplayInfo GetStampInfo(StampComponent stamp)
    {
        return new StampDisplayInfo
        {
            StampedName = stamp.StampedName,
            StampedColor = stamp.StampedColor
        };
    }

    private void OnInputTextMessage(Entity<PaperComponent> entity, ref PaperInputTextMessage args)
    {
        var ev = new PaperWriteAttemptEvent(entity.Owner, args.Actor); // starlight
        RaiseLocalEvent(args.Actor, ref ev);
        RaiseLocalEvent(entity.Owner, ref ev); // starlight
        if (ev.Cancelled)
            return;

        if (args.Text.Length <= entity.Comp.ContentSize)
        {
            SetContent(entity, args.Text);

            var paperStatus = string.IsNullOrWhiteSpace(args.Text) ? PaperStatus.Blank : PaperStatus.Written;

            if (TryComp<AppearanceComponent>(entity, out var appearance))
                _appearance.SetData(entity, PaperVisuals.Status, paperStatus, appearance);

            if (TryComp(entity, out MetaDataComponent? meta))
                _metaSystem.SetEntityDescription(entity, "", meta);

            _adminLogger.Add(LogType.Chat,
                LogImpact.Low,
                $"{ToPrettyString(args.Actor):player} has written on {ToPrettyString(entity):entity} the following text: {args.Text}");

            _audio.PlayPvs(entity.Comp.Sound, entity);
        }

        entity.Comp.Mode = PaperAction.Read;
        UpdateUserInterface(entity);
    }

    private void OnRandomPaperContentMapInit(Entity<RandomPaperContentComponent> ent, ref MapInitEvent args)
    {
        if (!_paperQuery.TryComp(ent, out var paperComp))
        {
            Log.Warning($"{ToPrettyString(ent)} has a {nameof(RandomPaperContentComponent)} but no {nameof(PaperComponent)}!");
            RemCompDeferred(ent, ent.Comp);
            return;
        }
        var dataset = _protoMan.Index(ent.Comp.Dataset);
        // Intentionally not using the Pick overload that directly takes a LocalizedDataset,
        // because we want to get multiple attributes from the same pick.
        var pick = _random.Pick(dataset.Values);

        // Name
        _metaSystem.SetEntityName(ent, Loc.GetString(pick));
        // Description
        _metaSystem.SetEntityDescription(ent, Loc.GetString($"{pick}.desc"));
        // Content
        SetContent((ent, paperComp), Loc.GetString($"{pick}.content"));

        // Our work here is done
        RemCompDeferred(ent, ent.Comp);
    }

    private void OnPaperWrite(Entity<ActivateOnPaperOpenedComponent> entity, ref PaperWriteEvent args)
    {
        _interaction.UseInHandInteraction(args.User, entity);
    }

    /// <summary>
    ///     Accepts the name and state to be stamped onto the paper, returns true if successful.
    /// </summary>
    public bool TryStamp(Entity<PaperComponent> entity, StampDisplayInfo stampInfo, string spriteStampState)
    {
        if (!entity.Comp.StampedBy.Contains(stampInfo))
        {
            entity.Comp.StampedBy.Add(stampInfo);

            // Starlight-start: Clean unfilled form and signature tags when stamping to finalize the document
            var cleanedContent = CleanUnfilledTags(entity.Comp.Content);
            if (cleanedContent != entity.Comp.Content)
                SetContent(entity, cleanedContent);
            // Starlight-end

            Dirty(entity);
            if (entity.Comp.StampState == null && TryComp<AppearanceComponent>(entity, out var appearance))
            {
                entity.Comp.StampState = spriteStampState;
                // Would be nice to be able to display multiple sprites on the paper
                // but most of the existing images overlap
                _appearance.SetData(entity, PaperVisuals.Stamp, entity.Comp.StampState, appearance);
            }
        }

        return true;
    }

    // BEGIN OF UMBRA ADDITIONS
    // Umbra: Send paper signing alt verb to the client if applicable.
    // Based on LockSystem.cs for alt-click behavior.
    private void AddSignVerb(Entity<PaperComponent> uid, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        // Starlight - borgs should always be able to sign things, most of them can't even hold a pen
        if (!HasComp<BorgChassisComponent>(args.User))
            // Pens have a `Write` tag.
            if (!args.Using.HasValue || !_tagSystem.HasTag(args.Using.Value, WriteTag))
                return;

        EntityUid user = args.User;
        // Starlight - track the pen used to sign
        EntityUid? pen = args.Using;

        AlternativeVerb verb = new()
        {
            Act = () =>
            {
                TrySign(uid, user, pen); // Starlight - add pen argument
            },
            Text = Loc.GetString("paper-component-verb-sign"),
            Priority = 4
            // Icon = Don't have an icon yet. Todo for later.
        };
        args.Verbs.Add(verb);
    }

    // Starlight start: Track pen used to sign
    public bool TrySign(Entity<PaperComponent> paper, EntityUid signer, EntityUid? pen = null)
    {
        // Starlight
        // Get entity's font, or fallback if there's not a custom one
        // We prioritize the pen, then the signer, then the paper
        SignatureConfig baseConfig = new();
        Log.Debug($"init: {baseConfig}");
        if (TryComp(paper, out CustomSignatureComponent? paperConf)) {
            Log.Debug($"saturating with paper: {paperConf.Config}");
            baseConfig = baseConfig.Saturate(paperConf.Config);
        }
        Log.Debug($"1: {baseConfig}");
        if (TryComp(signer, out CustomSignatureComponent? signerConf)) {
            Log.Debug($"saturating with signer: {signerConf.Config}");
            baseConfig = baseConfig.Saturate(signerConf.Config);
        }
        Log.Debug($"2: {baseConfig}");
        if (TryComp(pen, out CustomSignatureComponent? penConf)) {
            Log.Debug($"saturating with pen: {penConf.Config}");
            baseConfig = baseConfig.Saturate(penConf.Config);
        }
        Log.Debug($"3: {baseConfig}");

        // Generate display information.
        StampDisplayInfo info = new StampDisplayInfo
        {
            StampedName = SanitizeSignature(Name(signer)),
            StampedColor = baseConfig.PenColor!.Value,
            Type = StampType.Signature,
            Font = baseConfig.FontPath,
            Drawing = baseConfig.Drawing // Starlight
        };

        if (TryComp(pen, out SignatureCopierComponent? copier) && copier.Copied is { } copied) info = copied;

        // moved the paper signing event here, so that it becomes possible to cancel signing,
        // making the event dual-use.
        if (!paper.Comp.StampedBy.Contains(info))
        {
            // if this is met, it will be possible to stamp
            // there is no "can stamp" or equivalent method,
            // so this is as pretty as it gets.
            var eve = new PaperSignedEvent(signer, Pen: pen);
            RaiseLocalEvent(paper, ref eve);

            if (eve.Cancelled)
            {
                if (eve.FailReason != null)
                    _popupSystem.PopupClient(eve.FailReason, signer, signer);

                return false;
            }
        }
        // Starlight end

        // Try stamp with the info, return false if failed.
        if (TryStamp(paper, info, "paper_stamp-generic"))
        {
            _popupSystem.PopupClient(
                Loc.GetString(
                    "paper-component-action-signed-self",
                    ("target", paper)
                ),
                signer,
                signer
            );

            _popupSystem.PopupEntity(
                Loc.GetString(
                    "paper-component-action-signed-other",
                    ("user", signer),
                    ("target", paper)
                ),
                paper,
                Filter.PvsExcept(signer, entityManager: EntityManager),
                true
            );

            _audio.PlayPvs(paper.Comp.Sound, paper);

            _adminLogger.Add(LogType.Verb,
                LogImpact.Low,
                $"{ToPrettyString(signer):player} has signed {ToPrettyString(paper):paper}.");

            UpdateUserInterface(paper);

            return true;
        }

        return false;
    }
    // END OF UMBRA ADDITIONS

    /// <summary>
    ///     Copy any stamp information from one piece of paper to another.
    /// </summary>

    public void CopyStamps(Entity<PaperComponent?> source, Entity<PaperComponent?> target)
    {
        if (!Resolve(source, ref source.Comp) || !Resolve(target, ref target.Comp))
            return;

        target.Comp.StampedBy = new List<StampDisplayInfo>(source.Comp.StampedBy);
        target.Comp.StampState = source.Comp.StampState;
        Dirty(target);

        if (TryComp<AppearanceComponent>(target, out var appearance))
        {
            // delete any stamps if the stamp state is null
            _appearance.SetData(target, PaperVisuals.Stamp, target.Comp.StampState ?? "", appearance);
        }
    }

    public void SetContent(EntityUid entity, string content)
    {
        if (!TryComp<PaperComponent>(entity, out var paper))
            return;
        SetContent((entity, paper), content);
    }

    public void SetContent(Entity<PaperComponent> entity, string content)
    {
        entity.Comp.Content = content;
        Dirty(entity);
        UpdateUserInterface(entity);

        if (!TryComp<AppearanceComponent>(entity, out var appearance))
            return;

        var status = string.IsNullOrWhiteSpace(content)
            ? PaperStatus.Blank
            : PaperStatus.Written;

        _appearance.SetData(entity, PaperVisuals.Status, status, appearance);
    }

    private void UpdateUserInterface(Entity<PaperComponent> entity) => _uiSystem.SetUiState(entity.Owner, PaperUiKey.Key, new PaperBoundUserInterfaceState(entity.Comp.Content, entity.Comp.StampedBy, entity.Comp.Mode, entity.Comp.ExtendedMarkup)); // Starlight-edit

    # region Starlight

    private static readonly Regex RegexSignatureParens = new(@"^(.+?)(?:\s*\(.*\))+$", RegexOptions.Compiled);

    /// <summary>
    /// Sanitizes an entity's name into a proper signature by stripping any trailing parenthesized text.
    /// </summary>
    private string SanitizeSignature(string name)
    {
        var match = RegexSignatureParens.Match(name);
        if (!match.Success) return name;
        return match.Groups[1].Value;
    }

    private void OnSignatureRequest(Entity<PaperComponent> entity, ref PaperSignatureRequestMessage args)
    {
        var signature = GetPlayerSignature(args.Actor);
        var newText = ReplaceNthSignatureTag(entity.Comp.Content, args.SignatureIndex, signature);
        SetContent(entity, newText);

        _adminLogger.Add(LogType.Chat, LogImpact.Low,
            $"{ToPrettyString(args.Actor):player} signed {ToPrettyString(entity):entity} with signature: {signature}");
    }

    private void OnDateTimeRequest(Entity<PaperComponent> entity, ref PaperDateTimeRequestMessage args)
    {
        var date = _timeSystem.GetDate();
        var shiftTime = _timeSystem.GetShiftDuration();

        // shift time is more helpful than the date for rounds, date is still included for the flavor
        var formatted = Loc.GetString("paper-datetime-format",
            ("date", date),
            ("time", $"{(int)shiftTime.TotalHours:D2}:{shiftTime.Minutes:D2}"));

        var newText = ReplaceNthDateTimeTag(entity.Comp.Content, args.DateTimeIndex, formatted);
        SetContent(entity, newText);
    }

    /// <summary>
    /// Gets the player's signature using the identity system, including rank, name, and role.
    /// </summary>
    private string GetPlayerSignature(EntityUid player)
    {
        var name = string.Empty;
        var rank = string.Empty;
        var role = string.Empty;

        // Get name and job title from the equipped ID, falling back to the mind's name, then the entity name
        if (_inventory.TryGetSlotEntity(player, "id", out var idSlotEnt) &&
            _idCard.TryGetIdCard(idSlotEnt.Value, out var idCard))
        {
            name = idCard.Comp.FullName ?? string.Empty;
            role = idCard.Comp.LocalizedJobTitle ?? string.Empty;
        }

        if (string.IsNullOrEmpty(name))
        {
            name = _mind.TryGetMind(player, out _, out var mind) && !string.IsNullOrEmpty(mind.CharacterName)
                ? mind.CharacterName
                : MetaData(player).EntityName;
        }

        // Format: "Rank Name, Role" or fallback combinations
        var signature = string.Empty;
        if (!string.IsNullOrEmpty(rank) && !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(role))
        {
            signature = $"{rank} {name}, {role}";
        }
        else if (!string.IsNullOrEmpty(rank) && !string.IsNullOrEmpty(name))
        {
            signature = $"{rank} {name}";
        }
        else if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(role))
        {
            signature = $"{name}, {role}";
        }
        else
        {
            signature = name;
        }

        return signature;
    }

    /// <summary>
    /// Replaces the nth occurrence of [signature] tag with replacement text.
    /// </summary>
    private static string ReplaceNthSignatureTag(string text, int index, string replacement)
    {
        const string signatureTag = "[signature]";
        var currentIndex = 0;
        var pos = 0;

        while (pos < text.Length)
        {
            var foundPos = text.IndexOf(signatureTag, pos);
            if (foundPos == -1) break;

            if (currentIndex == index)
            {
                return text.Substring(0, foundPos) + replacement + text.Substring(foundPos + signatureTag.Length);
            }

            currentIndex++;
            pos = foundPos + signatureTag.Length;
        }

        return text;
    }

    /// <summary>
    /// Replaces the nth occurrence of [datetime] tag with replacement text.
    /// </summary>
    private static string ReplaceNthDateTimeTag(string text, int index, string replacement)
    {
        const string dateTimeTag = "[datetime]";
        var currentIndex = 0;
        var pos = 0;

        while (pos < text.Length)
        {
            var foundPos = text.IndexOf(dateTimeTag, pos);
            if (foundPos == -1) break;

            if (currentIndex == index)
            {
                return text.Substring(0, foundPos) + replacement + text.Substring(foundPos + dateTimeTag.Length);
            }

            currentIndex++;
            pos = foundPos + dateTimeTag.Length;
        }

        return text;
    }

    /// <summary>
    /// Removes any unfilled [form], [signature], and [datetime] tags, and converts [check] tags to ☐.
    /// Called when the paper is stamped to finalize the document.
    /// </summary>
    /// <param name="text">The paper text to clean</param>
    /// <returns>Text with unfilled tags cleaned</returns>
    private static string CleanUnfilledTags(string text)
    {
        return text.Replace("[form]", string.Empty)
                  .Replace("[signature]", string.Empty)
                  .Replace("[datetime]", string.Empty)
                  .Replace("[check]", "☐");
    }

    # endregion

}

/// <summary>
/// Event fired when using a pen on paper, opening the UI.
/// </summary>
[ByRefEvent]
public record struct PaperWriteEvent(EntityUid User, EntityUid Paper);

// starlight start - add editor field to event
/// <summary>
/// Cancellable event for attempting to write on a piece of paper.
/// </summary>
/// <param name="paper">The paper that the writing will take place on.</param>
[ByRefEvent]
public record struct PaperWriteAttemptEvent(EntityUid Paper, EntityUid Editor, string? FailReason = null, bool Cancelled = false);
// starlight end
