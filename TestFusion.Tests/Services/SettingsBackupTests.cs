using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Core.Enums;
using TestFusion.Core.Helpers;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class SettingsBackupTests {
    [Fact]
    public async Task SettingsBackup_RoundTripsNormalAndDebugSettingsWithoutCredentials() {
        await using var source = TestData.CreateInMemoryContext();
        await using var target = TestData.CreateInMemoryContext();
        var originalNavigation = PageNavigationDefaults.Create();
        originalNavigation["Debug/Index"].ShowBackToTop = false;
        originalNavigation["Analysis/Index"].ShowBackToLeft = false;
        source.ApplicationSettings.Add(new ApplicationSettings {
            Id = 1, WorkerEnabled = false, DataFetchingIntervalMinutes = 180, ManualMaxReportsPerSync = 42, AutomaticMaxReportsPerSync = 19,
            WorkerHeartbeatSeconds = 12, LogRetentionDays = 17, SlowRequestMs = 1001, SlowAnalysisMs = 1002, SlowPdfGenerationMs = 1003,
            SlowCarbonXMs = 1004, SlowSynchronizationMs = 1005, ShowDebugInformation = true,
            GroupTestsByBaseName = false, ShowFullySkippedTests = false, ShowTestDescriptions = false, AnalysisValidationEnabled = false,
            AnalysisValidationDisplayMode = AnalysisValidationDisplayModeEnum.Always, AnalysisResultIndicatorMode = AnalysisResultIndicatorModeEnum.StatusIcons,
            MatchCustomerName = false, MatchCustomerPhone = false, MatchCustomerMail = false, MatchCustomerNotes = false,
            PdfDefaultLayoutMode = PdfLayoutModeEnum.OneTestPerPage, PdfMaxInjectorsPerPage = 4, SamePartNumberGroupGapMinutes = 155,
            PageNavigationSettingsJson = NavigationSettingsHelper.SerializeNavigationPages(originalNavigation),
            InjectorOverviewSettingsJson = new InjectorOverviewSettings { ShowPartNumber = false, ShowSerialNumber = true, ActionMode = InjectorActionMode.Draggable }.ToJson(),
            ResultLimitSettingsJson = ResultLimitSettings.ToJson(new ResultLimitSettings {
                MaxOptions = 3, Rules = [new ResultLimitRule { FromTotal = 0, Step = 12 }]
            }),
            CarbonXEmailEncrypted = "source-email-secret", CarbonXPasswordEncrypted = "source-password-secret"
        });
        target.ApplicationSettings.Add(new ApplicationSettings {
            Id = 1, CarbonXEmailEncrypted = "target-email-secret", CarbonXPasswordEncrypted = "target-password-secret"
        });
        await source.SaveChangesAsync();
        await target.SaveChangesAsync();

        var exporter = new SettingsService(source, new UnusedSecretProtector(), NullLogger<SettingsService>.Instance);
        var importer = new SettingsService(target, new UnusedSecretProtector(), NullLogger<SettingsService>.Instance);
        var bytes = await exporter.ExportSettingsAsync();
        var json = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("source-email-secret", json);
        Assert.DoesNotContain("source-password-secret", json);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("carbonXEmail", json, StringComparison.OrdinalIgnoreCase);

        await using var stream = new MemoryStream(bytes);
        await importer.ImportSettingsAsync(stream);
        target.ChangeTracker.Clear();
        var imported = await target.ApplicationSettings.SingleAsync();
        Assert.Equal("target-email-secret", imported.CarbonXEmailEncrypted);
        Assert.Equal("target-password-secret", imported.CarbonXPasswordEncrypted);
        Assert.False(imported.WorkerEnabled);
        Assert.Equal(180, imported.DataFetchingIntervalMinutes);
        Assert.Equal(19, imported.AutomaticMaxReportsPerSync);
        Assert.Equal(17, imported.LogRetentionDays);
        Assert.True(imported.ShowDebugInformation);
        Assert.False(NavigationSettingsHelper.GetNavigationPages(imported)["Debug/Index"].ShowBackToTop);
        Assert.Equal(bytes, await importer.ExportSettingsAsync());
    }

    [Theory]
    [InlineData("missingRoot", "SettingsBackupInvalid")]
    [InlineData("missingNested", "SettingsBackupInvalid")]
    [InlineData("wrongVersion", "SettingsBackupVersionUnsupported")]
    [InlineData("invalidDisabledInterval", "SettingsBackupValuesInvalid")]
    [InlineData("invalidLogging", "SettingsBackupValuesInvalid")]
    [InlineData("invalidPdfLayout", "SettingsBackupInvalid")]
    [InlineData("numericEnum", "SettingsBackupInvalid")]
    [InlineData("invalidNavigation", "SettingsBackupInvalid")]
    [InlineData("nullNavigation", "SettingsBackupInvalid")]
    [InlineData("nullWorker", "SettingsBackupInvalid")]
    [InlineData("unknownCredential", "SettingsBackupInvalid")]
    [InlineData("invalidRules", "SettingsBackupValuesInvalid")]
    public async Task SettingsBackup_InvalidFilesLeaveSavedSettingsUnchanged(string mutation, string errorKey) {
        await using var db = TestData.CreateInMemoryContext();
        var service = new SettingsService(db, new UnusedSecretProtector(), NullLogger<SettingsService>.Instance);
        var before = await service.ExportSettingsAsync();
        var document = JsonNode.Parse(Encoding.UTF8.GetString(before))!.AsObject();
        switch (mutation) {
            case "missingRoot": document.Remove("groupTestsByBaseName"); break;
            case "missingNested": document["worker"]!.AsObject().Remove("enabled"); break;
            case "wrongVersion": document["version"] = 99; break;
            case "invalidDisabledInterval": document["worker"]!["enabled"] = false; document["worker"]!["intervalMinutes"] = 0; break;
            case "invalidLogging": document["diagnostics"]!["retentionDays"] = 0; break;
            case "invalidPdfLayout": document["pdfDefaultLayoutMode"] = "invalid"; break;
            case "numericEnum": document["pdfDefaultLayoutMode"] = 2; break;
            case "invalidNavigation": document["navigationPages"]!.AsObject().Remove("Debug/Index"); break;
            case "nullNavigation": document["navigationPages"]!["Debug/Index"] = null; break;
            case "nullWorker": document["worker"] = null; break;
            case "unknownCredential": document["carbonXPasswordEncrypted"] = "not-allowed"; break;
            case "invalidRules": document["resultLimitSettings"]!["rules"] = new JsonArray(); break;
        }

        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(document.ToJsonString()));
        var failure = await Assert.ThrowsAsync<SettingsBackupException>(() => service.ImportSettingsAsync(stream));
        Assert.Equal(errorKey, failure.ResourceKey);
        db.ChangeTracker.Clear();
        Assert.Equal(before, await service.ExportSettingsAsync());
    }

    [Fact]
    public async Task SettingsBackup_RejectsOversizedMalformedAndDuplicateFiles() {
        foreach (var (data, errorKey) in new[] {
            (new byte[SettingsBackupHelper.MaxFileBytes + 1], "SettingsBackupFileTooLarge"),
            (Encoding.UTF8.GetBytes("{invalid"), "SettingsBackupInvalid"),
            (Encoding.UTF8.GetBytes("{\"version\":1,\"version\":1}"), "SettingsBackupInvalid")
        }) {
            await using var stream = new MemoryStream(data);
            var failure = await Assert.ThrowsAsync<SettingsBackupException>(() => SettingsBackupHelper.ReadAsync(stream));
            Assert.Equal(errorKey, failure.ResourceKey);
        }
    }

    [Fact]
    public async Task SettingsBackup_AcceptsUtf8Bom() {
        var bytes = SettingsBackupHelper.Export(new ApplicationSettings());
        await using var stream = new MemoryStream(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(bytes).ToArray());
        var backup = await SettingsBackupHelper.ReadAsync(stream);
        Assert.Equal(SettingsBackup.CurrentVersion, backup.Version);
    }

    private sealed class UnusedSecretProtector : ISecretProtector {
        public string Protect(string value) => throw new InvalidOperationException("The backup must not access credentials.");
        public string Unprotect(string value) => throw new InvalidOperationException("The backup must not access credentials.");
    }
}
