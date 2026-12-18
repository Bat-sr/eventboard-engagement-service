using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EventBoard.EngagementService.Auth;
using EventBoard.EngagementService.Clients;
using EventBoard.EngagementService.Contracts;
using EventBoard.EngagementService.Data;
using EventBoard.EngagementService.Models;

namespace EventBoard.EngagementService.Controllers;

/// <summary>
/// Moved from ReviewController. The post (for the "activity has taken place" check) comes from event-service
/// and the reviewer's name comes from user-service. If one of them is down the answer is 503 and nothing is saved.
/// </summary>
[ApiController]
[Route("api/reviews")]
public class ReviewsController : ControllerBase
{
    private readonly EngagementDbContext _db;
    private readonly EventServiceClient _events;
    private readonly UserServiceClient _users;

    public ReviewsController(EngagementDbContext db, EventServiceClient events, UserServiceClient users)
    {
        _db = db;
        _events = events;
        _users = users;
    }

    // GET /api/reviews?revieweeId=   (the reviews shown on a profile, newest first)
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetForUser(string revieweeId)
    {
        var reviews = await _db.Reviews
            .Where(r => r.RevieweeId == revieweeId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return Ok(reviews);
    }

    // POST /api/reviews
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Submit([FromBody] SubmitReviewRequest request)
    {
        if (request == null) return Ok(new { success = false, error = "Invalid data" });

        var postId = request.PostId;
        var revieweeId = request.RevieweeId;
        var revieweeName = request.RevieweeName;
        var rating = request.Rating;
        var comment = request.Comment;
        var isAnonymous = request.IsAnonymous;

        if (rating < 1 || rating > 5)
            return Ok(new { success = false, error = "Rating must be between 1 and 5" });

        var reviewerId = User.GetUserId();
        if (reviewerId == null)
            return Ok(new { success = false, error = "Not authenticated" });

        if (reviewerId == revieweeId)
            return Ok(new { success = false, error = "You cannot review yourself" });

        int resolvedPostId = postId ?? 0;

        try
        {
            if (resolvedPostId != 0)
            {
                var post = await _events.GetPostSummaryAsync(resolvedPostId);
                if (post == null)
                    return Ok(new { success = false, error = "Post not found" });

                if (post.ActivityDate > DateTime.Now)
                    return Ok(new { success = false, error = "Reviews are only available after the activity has taken place." });

                // Prevent duplicate reviews for the same reviewee on the same post
                var existing = await _db.Reviews.AnyAsync(r =>
                    r.PostId == resolvedPostId &&
                    r.ReviewerId == reviewerId &&
                    r.RevieweeId == revieweeId);

                if (existing)
                    return Ok(new { success = false, error = "You have already reviewed this person for this post" });
            }
            else
            {
                // For direct profile reviews (postId = 0), prevent duplicate reviews per reviewer/reviewee pair
                var existing = await _db.Reviews.AnyAsync(r =>
                    r.PostId == 0 &&
                    r.ReviewerId == reviewerId &&
                    r.RevieweeId == revieweeId);

                if (existing)
                    return Ok(new { success = false, error = "You have already reviewed this user" });
            }

            var reviewer = await _users.GetUserAsync(reviewerId);
            var reviewerName = isAnonymous ? "Anonymous User" : (reviewer?.DisplayName ?? reviewer?.UserName ?? "Unknown");

            var review = new Review
            {
                PostId       = resolvedPostId,
                ReviewerId   = reviewerId,
                ReviewerName = reviewerName,
                RevieweeId   = revieweeId,
                RevieweeName = revieweeName,
                Rating       = rating,
                Comment      = comment,
                IsAnonymous  = isAnonymous,
                CreatedAt    = DateTime.Now
            };

            _db.Reviews.Add(review);
            await _db.SaveChangesAsync();

            var displayName = isAnonymous ? "Someone" : (reviewer?.DisplayName ?? reviewer?.UserName ?? "Someone");
            _db.Notifications.Add(new Notification
            {
                UserId    = revieweeId,
                Type      = "ReviewReceived",
                Title     = "New Review",
                Message   = $"{displayName} left you a {rating}-star review.",
                ActionUrl = "/Profile/Index",
                CreatedAt = DateTime.Now
            });
            await _db.SaveChangesAsync();

            return Ok(new { success = true });
        }
        catch (DependencyUnavailableException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, error = "Service temporarily unavailable" });
        }
    }

    // PUT /api/reviews/profile   (update the direct profile review, postId = 0)
    [HttpPut("profile")]
    [Authorize]
    public async Task<IActionResult> Update([FromBody] UpdateReviewRequest request)
    {
        if (request == null) return Ok(new { success = false, error = "Invalid data" });

        var revieweeId = request.RevieweeId;
        var rating = request.Rating;
        var comment = request.Comment;
        var isAnonymous = request.IsAnonymous;

        if (rating < 1 || rating > 5)
            return Ok(new { success = false, error = "Rating must be between 1 and 5" });

        var reviewerId = User.GetUserId();
        if (reviewerId == null)
            return Ok(new { success = false, error = "Not authenticated" });

        if (reviewerId == revieweeId)
            return Ok(new { success = false, error = "You cannot review yourself" });

        // Find the existing direct-profile review
        var existing = await _db.Reviews.FirstOrDefaultAsync(r =>
            r.PostId == 0 &&
            r.ReviewerId == reviewerId &&
            r.RevieweeId == revieweeId);

        if (existing == null)
            return Ok(new { success = false, error = "No existing review found to update" });

        try
        {
            var reviewer = await _users.GetUserAsync(reviewerId);
            existing.ReviewerName = isAnonymous ? "Anonymous User" : (reviewer?.DisplayName ?? reviewer?.UserName ?? "Unknown");
        }
        catch (DependencyUnavailableException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, error = "Service temporarily unavailable" });
        }

        existing.Rating       = rating;
        existing.Comment      = comment;
        existing.IsAnonymous  = isAnonymous;

        await _db.SaveChangesAsync();

        return Ok(new { success = true });
    }
}
