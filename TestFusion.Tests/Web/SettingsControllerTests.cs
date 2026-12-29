using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Text;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Tests.Helpers;
using TestFusion.Web.Controllers;

namespace TestFusion.Tests.Web;

public class SettingsControllerTests
{
    [Fact]
    public async Task Index_ReturnsView()
    {
        var settingsService = new TestSettingsService();
        var controller = new SettingsController(settingsService, new TestStringLocalizer());

        var result = await controller.Index(returnUrl: null);

        var view = Assert.IsType<ViewResult>(result);
        Assert.IsType<SettingsViewModel>(view.Model);
    }

    [Fact]
    public async Task ExportSettings_ReturnsPortableJsonFile() {
        var controller = new SettingsController(new TestSettingsService(), new TestStringLocalizer());
        var result = Assert.IsType<FileContentResult>(await controller.ExportSettings());
        Assert.Equal("application/json", result.ContentType);
        Assert.EndsWith(".json", result.FileDownloadName);
        await using var stream = new MemoryStream(result.FileContents);
        var backup = await SettingsBackupHelper.ReadAsync(stream);
        Assert.Equal(SettingsBackup.CurrentVersion, backup.Version);
    }

    [Fact]
    public async Task ImportSettings_ValidFileUpdatesSettingsAndRedirects() {
        var service = new TestSettingsService();
        var controller = new SettingsController(service, new TestStringLocalizer());
        ControllerTestHelper.AttachHttpContext(controller);
        var bytes = SettingsBackupHelper.Export(new ApplicationSettings { WorkerEnabled = false, DataFetchingIntervalMinutes = 45 });
        await using var stream = new MemoryStream(bytes);
        var file = new FormFile(stream, 0, bytes.Length, "file", "settings.json");

        var result = Assert.IsType<RedirectToActionResult>(await controller.ImportSettings(file, "/Home"));
        Assert.Equal(nameof(SettingsController.Index), result.ActionName);
        Assert.Equal("/Home", result.RouteValues!["returnUrl"]);
        Assert.False(service.Settings.WorkerEnabled);
        Assert.Equal(45, service.Settings.DataFetchingIntervalMinutes);
        Assert.NotNull(controller.TempData["Success"]);
    }

    [Fact]
    public async Task ImportSettings_InvalidFileReportsErrorAndKeepsSettings() {
        var service = new TestSettingsService();
        var controller = new SettingsController(service, new TestStringLocalizer());
        ControllerTestHelper.AttachHttpContext(controller);
        var bytes = Encoding.UTF8.GetBytes("{}");
        await using var stream = new MemoryStream(bytes);
        var file = new FormFile(stream, 0, bytes.Length, "file", "invalid.json");

        var result = Assert.IsType<RedirectToActionResult>(await controller.ImportSettings(file, "https://example.com"));
        Assert.Null(result.RouteValues!["returnUrl"]);
        Assert.NotNull(controller.TempData["SettingsImportError"]);
        Assert.True(service.Settings.WorkerEnabled);
    }
}
