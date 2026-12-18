using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EventBoard.EngagementService.Auth;
using EventBoard.EngagementService.Data;

namespace EventBoard.EngagementService.Controllers;

/// <summary>The notification bell. Moved from NotificationController. The user id comes from the token.</summary>
[ApiController]
[Route("api/notifications")]
public class NotificationsController : ControllerBase
{
    private readonly EngagementDbContext _db;

    public NotificationsController(EngagementDbContext db)
    {
        _db = db;
    }

    // GET /api/notifications/unread
    [HttpGet("unread")]
    [Authorize]
    public async Task<IActionResult> GetUnread()
    {
        var userId = User.GetUserId();
        if (userId == null) return Unauthorized();

        var notifications = await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .OrderByDescending(n => n.CreatedAt)
            .Take(20)
            .Select(n => new
            {
                n.Id,
                n.Type,
                n.Title,
                n.Message,
                n.ActionUrl,
                n.CreatedAt,
                n.IsRead
            })
            .ToListAsync();

        return Ok(notifications);
    }

    // POST /api/notifications/{id}/read
    [HttpPost("{id:int}/read")]
    [Authorize]
    public async Task<IActionResult> MarkRead(int id)
    {
        var userId = User.GetUserId();
        if (userId == null) return Unauthorized();

        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);

        if (notification == null) return NotFound();

        notification.IsRead = true;
        await _db.SaveChangesAsync();

        return Ok(new { success = true });
    }

    // POST /api/notifications/read-all
    [HttpPost("read-all")]
    [Authorize]
    public async Task<IActionResult> MarkAllRead()
    {
        var userId = User.GetUserId();
        if (userId == null) return Unauthorized();

        await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

        return Ok(new { success = true });
    }
}
