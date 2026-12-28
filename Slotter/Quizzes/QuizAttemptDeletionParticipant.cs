using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Quizzes;

/// <summary>Deleting an account deletes its quiz attempts.</summary>
public sealed class QuizAttemptDeletionParticipant : IUserDeletionParticipant
{
    public Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct) =>
        db.QuizAttempts.Where(a => a.UserId == user.Id).ExecuteDeleteAsync(ct);
}
