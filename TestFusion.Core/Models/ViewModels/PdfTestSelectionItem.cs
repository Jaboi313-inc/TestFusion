using TestFusion.Core.Helpers;

namespace TestFusion.Core.Models.ViewModels;

public sealed record PdfTestResultIndicator(string Title, string TargetId, int? ResultColor, bool IsSkipped) {
    public bool IsRedResult => ResultColor is int color && TestResultStatusHelper.IsRedSelection(color);
    public bool IsGreenOrWorse => ResultColor is int color && TestResultStatusHelper.IsGreenOrWorseSelection(color);
}

public sealed record PdfTestSelectionInjector(string Title, IReadOnlyList<PdfTestResultIndicator> Indicators);

public sealed record PdfTestSelectionCustomerGroup(string Name, IReadOnlyList<PdfTestSelectionInjector> Injectors);

public sealed record PdfTestSelectionItem(int TestId, string Key, IReadOnlyList<PdfTestSelectionCustomerGroup> CustomerGroups) {
    public bool HasRedResult => CustomerGroups.SelectMany(group => group.Injectors).SelectMany(injector => injector.Indicators).Any(indicator => indicator.IsRedResult);
    public bool HasGreenOrWorse => CustomerGroups.SelectMany(group => group.Injectors).SelectMany(injector => injector.Indicators).Any(indicator => indicator.IsGreenOrWorse);
}
