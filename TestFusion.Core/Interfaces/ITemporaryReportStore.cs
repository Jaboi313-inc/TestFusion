using TestFusion.Core.Models.TestResult;

namespace TestFusion.Core.Interfaces;

public interface ITemporaryReportStore {
    void Save(TestResultModel report);
    TestResultModel? Find(string id);
}
