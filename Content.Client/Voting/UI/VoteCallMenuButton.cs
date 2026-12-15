using Content.Client._Starlight.Voting.UI;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Voting.UI
{
    /// <summary>
    ///     LITERALLY just a button that opens the vote call menu.
    ///     Automatically disables itself if the client cannot call votes.
    /// </summary>
    public sealed partial class VoteCallMenuButton : Button
    {
        [Dependency] private IVoteManager _voteManager = default!;

        private VoteCallWindow? _voteCallMenu; // Starlight-edit

        public VoteCallMenuButton()
        {
            IoCManager.InjectDependencies(this);

            Text = Loc.GetString("ui-vote-menu-button");
            ToggleMode = true;
            OnPressed += OnOnPressed;
        }

        private void OnOnPressed(ButtonEventArgs obj)
        {
            if (_voteCallMenu is { IsOpen: true })
            {
                _voteCallMenu.Close();
                return;
            }

            _voteCallMenu = new VoteCallWindow(); // Starlight-edit
            _voteCallMenu.OnClose += () => Pressed = false;
            _voteCallMenu.OpenCentered();
        }

        protected override void EnteredTree()
        {
            base.EnteredTree();

            UpdateCanCall(_voteManager.CanCallVote);
            _voteManager.CanCallVoteChanged += UpdateCanCall;
        }

        protected override void ExitedTree()
        {
            base.ExitedTree();

            if (_voteCallMenu is { IsOpen: true })
                _voteCallMenu.Close();

            _voteManager.CanCallVoteChanged -= UpdateCanCall; // Starlight-edit
        }

        private void UpdateCanCall(bool canCall)
        {
            Disabled = !canCall;
        }
    }
}
