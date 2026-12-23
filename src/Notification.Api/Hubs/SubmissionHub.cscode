
using Microsoft.AspNetCore.SignalR;

namespace Notification.Api.Hubs;

public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(string submissionId)
    {
        if (!Guid.TryParse(submissionId, out var id) ||
            id == Guid.Empty)
        {
            throw new HubException("Ma bai nop khong hop le.");
        }

        return Groups.AddToGroupAsync(
            Context.ConnectionId,
            SubmissionGroups.ForSubmission(id)
        );
    }
}

public static class SubmissionGroups
{
    public static string ForSubmission(Guid submissionId)
    {
        return $"submission:{submissionId}";
    }
}
