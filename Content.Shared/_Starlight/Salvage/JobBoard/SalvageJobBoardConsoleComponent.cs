// ReSharper disable CheckNamespace

namespace Content.Shared.Salvage.JobBoard;

public sealed partial class SalvageJobBoardConsoleComponent : Component
{
    /// <summary>
    /// If labels should be placed in the user's hand.
    /// </summary>
    [DataField]
    public bool PrintInHand = false;
}
