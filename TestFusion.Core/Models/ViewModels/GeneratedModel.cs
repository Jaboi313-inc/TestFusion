using TestFusion.Core.Models.TestResult;

namespace TestFusion.Core.Models;

public class GeneratedModel
{
    public List<TestResultViewModel> Injectors { get; set; } = new();
    public List<TestModel> AllTests { get; set; } = new();
    public List<string> SelectedIds { get; set; } = new();

    public ApplicationSettings Settings { get; set; } = new();
}
