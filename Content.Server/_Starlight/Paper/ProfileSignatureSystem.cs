using Content.Shared._Starlight.Paper;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;

namespace Content.Server._Starlight.Paper;

public sealed class ProfileSignatureSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (args.Profile.Signature == "" || !HasComp<HumanoidAppearanceComponent>(args.Mob))
            return;

        var existed = EnsureComp<CustomSignatureComponent>(args.Mob, out var signature);
        signature.Config = existed
            ? signature.Config with { Drawing = args.Profile.Signature }
            : new SignatureConfig(null, null, args.Profile.Signature);
        Dirty(args.Mob, signature);
    }
}
