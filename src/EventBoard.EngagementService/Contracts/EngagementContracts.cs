namespace EventBoard.EngagementService.Contracts;

/// <summary>One notification sent by event-service. SourceKey makes the delivery safe to repeat.</summary>
public class NotificationRequest
{
    public string UserId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? SourceKey { get; set; }
}

public class SubmitReviewRequest
{
    public int? PostId { get; set; }
    public string RevieweeId { get; set; } = string.Empty;
    public string RevieweeName { get; set; } = string.Empty;
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public bool IsAnonymous { get; set; }
}

public class UpdateReviewRequest
{
    public string RevieweeId { get; set; } = string.Empty;
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public bool IsAnonymous { get; set; }
}

/// <summary>The part of a post that engagement-service needs (client side of event-service).</summary>
public class PostSummaryDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime ActivityDate { get; set; }
    public string? OwnerId { get; set; }
}

/// <summary>The part of a user profile that engagement-service needs (client side of user-service).</summary>
public class UserProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public string? DisplayName { get; set; }
    public string? ProfileSlug { get; set; }
}
