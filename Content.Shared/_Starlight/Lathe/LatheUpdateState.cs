// ReSharper disable CheckNamespace
namespace Content.Shared.Lathe;

public sealed partial class LatheUpdateState
{
    public TimeSpan ProductionStartTime;
    public TimeSpan ProductionLength;

    public bool HasReagentSpeed;
    public bool LubeActive;
    public float LubeFactor = 1f;
    public int LubePrintsLeft;
}
