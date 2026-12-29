using Microsoft.AspNetCore.Mvc;
using TestFusion.Core.Interfaces;

namespace TestFusion.Web.Controllers;

public sealed class DatabaseConnectionController(IDatabaseConnectionCheck connection) : Controller {
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Check(CancellationToken cancellationToken) {
        return await connection.CanConnectAsync(cancellationToken) ? NoContent() : StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
}
