namespace TestFusion.Core.Models;

public class PageNavigationSettings
{
    public bool ShowBackToLeft { get; set; }
    public bool ShowBackToTop { get; set; }
    public bool ShowBackToStart { get; set; }

    public (bool Left, bool Top, bool Start) GetVisibleButtons(double scrollX, double scrollY) {
        var horizontallyScrolled = scrollX > 100;
        var verticallyScrolled = scrollY > 250;
        return (ShowBackToLeft && horizontallyScrolled, ShowBackToTop && verticallyScrolled, ShowBackToStart && horizontallyScrolled && verticallyScrolled);
    }
}