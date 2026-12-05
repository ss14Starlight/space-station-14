// ReSharper disable CheckNamespace
namespace Content.Shared.Execution;

public sealed partial class ExecutionComponent
{
    /// <summary>
    /// How long the gun execution do-after lasts.
    /// </summary>
    [DataField]
    public float GunDoAfterDuration = 6f;

    [DataField]
    public LocId InternalGunExecutionMessage = "execution-popup-gun-initial-internal";

    [DataField]
    public LocId ExternalGunExecutionMessage = "execution-popup-gun-initial-external";

    [DataField]
    public LocId CompleteInternalGunExecutionMessage = "execution-popup-gun-complete-internal";

    [DataField]
    public LocId CompleteExternalGunExecutionMessage = "execution-popup-gun-complete-external";

    [DataField]
    public LocId InternalSelfGunExecutionMessage = "execution-popup-self-gun-initial-internal";

    [DataField]
    public LocId ExternalSelfGunExecutionMessage = "execution-popup-self-gun-initial-external";

    [DataField]
    public LocId CompleteInternalSelfGunExecutionMessage = "execution-popup-self-gun-complete-internal";

    [DataField]
    public LocId CompleteExternalSelfGunExecutionMessage = "execution-popup-self-gun-complete-external";
}
