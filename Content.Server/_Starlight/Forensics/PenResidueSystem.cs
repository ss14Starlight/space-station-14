using Content.Server.Forensics;
using Content.Server._Starlight.Devil;
using Content.Shared.Paper;

namespace Content.Server._Starlight.Forensics;

public sealed partial class PenResidueSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ResidueComponent, PaperWriteEvent>(OnPaperWrite);
        SubscribeLocalEvent<PaperComponent, PaperSignedEvent>(OnPaperSigned, after: [typeof(DevilSystem)]);
    }

    private void OnPaperWrite(Entity<ResidueComponent> pen, ref PaperWriteEvent args)
    {
        AddResidue(pen.Comp, args.Paper);
    }

    private void OnPaperSigned(Entity<PaperComponent> paper, ref PaperSignedEvent args)
    {
        if (!args.Cancelled && TryComp<ResidueComponent>(args.Pen, out var residue))
            AddResidue(residue, paper);
    }

    private void AddResidue(ResidueComponent residue, EntityUid paper) => EnsureComp<ForensicsComponent>(paper).Residues.Add(string.IsNullOrEmpty(residue.ResidueColor)
            ? Loc.GetString("forensic-residue", ("adjective", residue.ResidueAdjective))
            : Loc.GetString("forensic-residue-colored", ("color", residue.ResidueColor), ("adjective", residue.ResidueAdjective)));
}
