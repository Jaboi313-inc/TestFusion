using Microsoft.Extensions.Localization;
using TestFusion.Core;

namespace TestFusion.Maui.Views;

public partial class AnalysisPage : ContentPage {
    public AnalysisPage(IStringLocalizer<SharedResource> localizer) {
        InitializeComponent();

        Title = localizer["SettingsSectionAnalysis"];
        Heading.Text = Title;
    }
}
