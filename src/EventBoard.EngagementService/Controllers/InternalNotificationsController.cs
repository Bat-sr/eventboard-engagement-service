using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EventBoard.EngagementService.Contracts;
using EventBoard.EngagementService.Data;
using EventBoard.EngagementService.Models;

namespace EventBoard.EngagementService.Controllers;

/// <summary>Receives notifications from event-service (the outbox dispatcher). Service token only.</summary>
[ApiController]
[Route("internal/notifications")]
public class InternalNotificationsController : ControllerBase
{
    private readonly EngagementDbContext _db;
    private readonly ILogger<InternalNotificationsController> _logger;

    public InternalNotificationsController(EngagementDbContext db, ILogger<InternalNotificationsController> logger)
    {
        _db = db;
        _logger = logger;
    }

    // POST /internal/notifications   body: [ { userId, type, title, message, actionUrl, createdAt, sourceKey }, ... ]
    // Idempotent: an item whose SourceKey is already stored is skipped, so the sender may retry safely.
    [HttpPost]
    [Authorize(Policy = "Service")]
    public async Task<IActionResult> Receive([FromBody] List<NotificationRequest> items)
    {
        if (items == null) return BadRequest();

        var seenInThisBatch = new HashSet<string>();
        var added = 0;

        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.UserId)) continue;

            if (!string.IsNullOrEmpty(item.SourceKey))
            {
                if (!seenInThisBatch.Add(item.SourceKey)) continue;
                if (await _db.Notifications.AnyAsync(n => n.SourceKey == item.SourceKey)) continue;
            }

            _db.Notifications.Add(new Notification
            {
                UserId    = item.UserId,
                // Cut to the column sizes, so one long text can never block the whole queue.
                Type      = Cut(item.Type, 50),
                Title     = Cut(item.Title, 120),
                Message   = Cut(item.Message, 400),
                ActionUrl = item.ActionUrl,
                IsRead    = false,
                CreatedAt = item.CreatedAt == default ? DateTime.Now : item.CreatedAt,
                SourceKey = string.IsNullOrEmpty(item.SourceKey) ? null : Cut(item.SourceKey, 100)
            });
            added++;
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // For example two copies delivered the same SourceKey at the same moment.
            // 503 tells the sender to try again, and the retry then skips the stored items.
            _logger.LogWarning(ex, "Could not store {Count} notifications, the sender will retry", added);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return NoContent();
    }

    private static string Cut(string? value, int max)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value.Length <= max ? value : value.Substring(0, max);
    }
}
