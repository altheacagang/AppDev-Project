using System.Security.Claims;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Data
{
    public class VerifiedStudentRequirement : IAuthorizationRequirement { }

    public class VerifiedStudentHandler : AuthorizationHandler<VerifiedStudentRequirement>
    {
        private readonly ApplicationDbContext _db;
        public VerifiedStudentHandler(ApplicationDbContext db) => _db = db;

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context, VerifiedStudentRequirement requirement)
        {
            if (!context.User.IsInRole("Student")) return;

            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return;

            var approved = await _db.StudentVerifications.AnyAsync(v =>
                v.UserId == userId && v.Status == VerificationStatus.Approved);

            if (approved) context.Succeed(requirement);
        }
    }
}