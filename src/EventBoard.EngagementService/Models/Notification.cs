using System.ComponentModel.DataAnnotations;

namespace EventBoard.EngagementService.Models;

public class Notification
{
    [Key]
    public int Id { get; set; }

    // The user lives in user-service, so this is a plain id (no foreign key).
    [Required]
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// Notification type: InvitationReceived, InvitationAccepted, InvitationRejected,
    /// ApplicationReceived, ApplicationAccepted, ApplicationRejected, ReviewReceived
    /// </summary>
    [MaxLength(50)]
    public string Type { get; set; } = string.Empty;

    [MaxLength(120)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(400)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Optional URL to navigate to when the user clicks the notification.</summary>
    public string? ActionUrl { get; set; }

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// Identifies where the notification came from (for example "events-outbox-42").
    /// A second delivery with the same key is ignored. Null for notifications created here.
    /// </summary>
    [MaxLength(100)]
    public string? SourceKey { get; set; }
}
