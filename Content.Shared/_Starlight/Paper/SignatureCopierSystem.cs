using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Verbs;

namespace Content.Shared._Starlight.Paper;

public sealed partial class SignatureCopierSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PaperComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<SignatureCopierComponent, GetVerbsEvent<Verb>>(OnGetPenVerbs);
    }

    private void OnGetPenVerbs(Entity<SignatureCopierComponent> pen, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || pen.Comp.Copied == null)
            return;

        var user = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("signature-copier-clear-verb"),
            Act = () =>
            {
                pen.Comp.Copied = null;
                Dirty(pen);
                _popup.PopupClient(Loc.GetString("signature-copier-cleared"), user, user);
            },
        });
    }

    private void OnGetVerbs(Entity<PaperComponent> paper, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Using is not { } pen || !TryComp<SignatureCopierComponent>(pen, out var copier))
            return;

        var user = args.User;
        var nameCounts = new Dictionary<string, int>();
        foreach (var stamp in paper.Comp.StampedBy)
        {
            if (stamp.Type != StampType.Signature)
                continue;

            var info = stamp;
            var count = nameCounts[info.StampedName] = nameCounts.GetValueOrDefault(info.StampedName) + 1;
            args.Verbs.Add(new Verb
            {
                Text = count == 1
                    ? info.StampedName
                    : Loc.GetString("signature-copier-verb-numbered", ("name", info.StampedName), ("number", count)),
                Category = VerbCategory.CopySignature,
                Act = () =>
                {
                    copier.Copied = info;
                    Dirty(pen, copier);
                    _popup.PopupClient(Loc.GetString("signature-copier-copied", ("name", info.StampedName)), user, user);
                },
            });
        }
    }
}
