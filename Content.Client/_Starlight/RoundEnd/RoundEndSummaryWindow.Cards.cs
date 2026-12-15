using System.Numerics;
using Robust.Client.UserInterface.Controls;
using static Robust.Client.UserInterface.Controls.BoxContainer;

// ReSharper disable once CheckNamespace
namespace Content.Client.RoundEnd;

public sealed partial class RoundEndSummaryWindow
{
    private BoxContainer MakeCardsTab(string cardsText)
    {
        var cardsTab = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            Name = Loc.GetString("round-end-summary-window-cards-tab-title")
        };

        var searchContainer = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            Margin = new Thickness(10, 10, 10, 5),
            VerticalExpand = false,
            HorizontalExpand = true
        };

        var searchLabel = new Label
        {
            Text = Loc.GetString("round-end-summary-window-search-label"),
            MinSize = new Vector2(80, 0),
            VerticalAlignment = VAlignment.Center
        };

        var searchInput = new LineEdit
        {
            PlaceHolder = Loc.GetString("round-end-summary-window-search-placeholder"),
            HorizontalExpand = true,
            MinHeight = 30
        };

        searchContainer.AddChild(searchLabel);
        searchContainer.AddChild(searchInput);
        cardsTab.AddChild(searchContainer);

        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            Margin = new Thickness(10)
        };

        var cardsLabel = new RichTextLabel();
        UpdateRoundEndTextForSearch(cardsLabel, cardsText, "");
        searchInput.OnTextChanged += args => UpdateRoundEndTextForSearch(cardsLabel, cardsText, args.Text);

        scroll.AddChild(cardsLabel);
        cardsTab.AddChild(scroll);

        return cardsTab;
    }
}
