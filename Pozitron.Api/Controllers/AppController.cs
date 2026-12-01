using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pozitron.Api.Data;
using Pozitron.Api.Entitites;

namespace Pozitron.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class AppController : ControllerBase
{
    private readonly AppDbContext _context;

    public AppController(AppDbContext context)
    {
        _context = context;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value!);

    [HttpGet("updates")]
    public async Task<IActionResult> GetUpdates()
    {
        var user = await _context.Users.FindAsync(CurrentUserId);
        if (user == null) return NotFound();

        var releases = await _context.AppReleases
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        if (releases.Count == 0)
            return Ok(new { hasUpdates = false, latestVersion = (string?)null, updates = Array.Empty<object>() });

        var latest = releases[0];
        if (user.LastSeenVersion == latest.Version)
            return Ok(new { hasUpdates = false, latestVersion = latest.Version, updates = Array.Empty<object>() });

        var unseen = new List<AppRelease>();
        foreach (var r in releases)
        {
            if (r.Version == user.LastSeenVersion) break;
            unseen.Add(r);
            if (string.IsNullOrEmpty(user.LastSeenVersion)) break; // Первому входу показываем только последний
        }

        return Ok(new
        {
            hasUpdates = unseen.Count > 0,
            latestVersion = latest.Version,
            updates = unseen.Select(u => new { u.Version, u.Notes, u.CreatedAt })
        });
    }

    [HttpPost("mark-seen")]
    public async Task<IActionResult> MarkSeen([FromBody] MarkSeenRequest req)
    {
        var user = await _context.Users.FindAsync(CurrentUserId);
        if (user == null) return NotFound();
        user.LastSeenVersion = req.Version;
        await _context.SaveChangesAsync();
        return Ok();
    }

    [HttpPost("release")]
    public async Task<IActionResult> CreateRelease([FromBody] CreateReleaseRequest req)
    {
        var user = await _context.Users.FindAsync(CurrentUserId);
        if (user == null || user.Role != UserRole.Admin) return Forbid();

        if (string.IsNullOrWhiteSpace(req.Version) || string.IsNullOrWhiteSpace(req.Notes))
            return BadRequest("Укажите версию и описание");

        _context.AppReleases.Add(new AppRelease
        {
            Id = Guid.NewGuid(),
            Version = req.Version.Trim(),
            Notes = req.Notes.Trim(),
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        return Ok();
    }
}

public class MarkSeenRequest
{
    public string Version { get; set; } = string.Empty;
}

public class CreateReleaseRequest
{
    public string Version { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}
