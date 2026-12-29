using Microsoft.AspNetCore.Mvc;
using TestFusion.Core.Interfaces;
using TestFusion.Web.Controllers;

namespace TestFusion.Tests.Web;

public class DatabaseConnectionControllerTests {
    [Fact]
    public async Task Check_Connected_ReturnsNoContent() {
        var controller = new DatabaseConnectionController(new ConnectionCheck(true));
        Assert.IsType<NoContentResult>(await controller.Check(CancellationToken.None));
    }

    [Fact]
    public async Task Check_Unavailable_ReturnsServiceUnavailable() {
        var controller = new DatabaseConnectionController(new ConnectionCheck(false));
        var result = Assert.IsType<StatusCodeResult>(await controller.Check(CancellationToken.None));
        Assert.Equal(503, result.StatusCode);
    }

    private sealed class ConnectionCheck(bool connected) : IDatabaseConnectionCheck {
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default) => Task.FromResult(connected);
    }
}
