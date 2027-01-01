using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Infrastructure.Persistence;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public HealthController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var utc = DateTime.UtcNow;
        try
        {
            await _context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                var connection = _context.Database.GetDbConnection();
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT 1";
                var result = await command.ExecuteScalarAsync(cancellationToken);
                if (result != null && result != DBNull.Value && Convert.ToInt32(result) == 1)
                {
                    return Ok(new { status = "ok", db = "ok", utc });
                }
            }
            finally
            {
                await _context.Database.CloseConnectionAsync();
            }
        }
        catch
        {
            // fall through to unhealthy response
        }

        return StatusCode(503, new { status = "error", db = "unavailable", utc });
    }
}
