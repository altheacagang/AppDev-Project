
using System.Security.Claims;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Data
{
    public class VerifiedStudentRequirement
        : IAuthorizationRequirement
    {
    }

    public class VerifiedStudentHandler
        : AuthorizationHandler<VerifiedStudentRequirement>
    {
        private readonly ApplicationDbContext _db;

        public VerifiedStudentHandler(
            ApplicationDbContext db)
        {
            _db = db;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            VerifiedStudentRequirement requirement)
        {
            // Only student accounts are eligible
            if (!context.User.IsInRole("Student"))
                return;

            var userId = context.User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return;

            // Get the latest verification application
            var latestRequest = await _db.StudentVerifications
                .AsNoTracking()
                .Where(v => v.UserId == userId)
                .OrderByDescending(v => v.SubmittedAt)
                .ThenByDescending(v => v.VerificationId)
                .FirstOrDefaultAsync();

            // Only approved students can access
            // verified-student features
            if (latestRequest?.Status ==
                VerificationStatus.Approved)
            {
                context.Succeed(requirement);
            }
        }
    }
}
