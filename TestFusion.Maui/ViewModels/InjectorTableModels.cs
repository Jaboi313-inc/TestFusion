using TestFusion.Core.Models;

namespace TestFusion.Maui.ViewModels;

public sealed record ReportLimitOption(int Value, string Label);

public sealed record InjectorTableColumn(string Key, string Header);

public sealed record InjectorTableRow(TestReportModel Report, IReadOnlyList<string> Cells);
