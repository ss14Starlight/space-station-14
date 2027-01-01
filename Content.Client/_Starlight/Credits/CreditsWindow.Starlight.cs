using Content.Client.Stylesheets;
using Content.Shared.CCVar;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;
using static Robust.Client.UserInterface.Controls.BoxContainer;

// ReSharper disable once CheckNamespace
namespace Content.Client.Credits;

public sealed partial class CreditsWindow
{
    private static readonly ResPath StarlightContributorsPath = new("/Credits/_Starlight/Contributors.txt");

    private void PopulateStarlightContributors(BoxContainer container)
    {
        container.RemoveAllChildren();

        var linkGithub = _cfg.GetCVar(CCVars.InfoLinksGithub);
        var contributeButton = new Button
        {
            Text = Loc.GetString("credits-window-contribute-button"),
            Visible = linkGithub != "",
        };
        contributeButton.OnPressed += _ => IoCManager.Resolve<IUriOpener>().OpenUri(linkGithub);

        container.AddChild(new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalAlignment = HAlignment.Center,
            SeparationOverride = 20,
            Children =
            {
                new Label { Text = Loc.GetString("credits-window-contributor-encouragement-label") },
                contributeButton,
            },
        });

        container.AddChild(new Label
        {
            StyleClasses = { StyleClass.LabelHeading },
            Text = Loc.GetString("credits-window-starlight-contributors-section-title"),
        });

        var names = _resourceManager.ContentFileReadAllText(StarlightContributorsPath)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var label = new RichTextLabel();
        label.SetMessage(string.Join(", ", names));
        container.AddChild(label);
    }
}
