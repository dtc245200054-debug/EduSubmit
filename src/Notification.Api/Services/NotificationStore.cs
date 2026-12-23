
using System.Collections.Concurrent;
using EduSubmit.Contracts;

namespace Notification.Api.Services;

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<Guid, SubmissionNotification>
        _notifications = new();

    public void Save(SubmissionGradedEvent gradedEvent)
    {
        var notification = new SubmissionNotification(
            gradedEvent.SubmissionId,
            gradedEvent.StudentCode,
            gradedEvent.Score,
            gradedEvent.Status,
            gradedEvent.GradedAt
        );

        _notifications[gradedEvent.SubmissionId] = notification;
    }

    public SubmissionNotification? Get(Guid submissionId)
    {
        return _notifications.TryGetValue(
            submissionId,
            out var notification)
            ? notification
            : null;
    }
}

public sealed record SubmissionNotification(
    Guid SubmissionId,
    string StudentCode,
    int Score,
    string Status,
    DateTimeOffset GradedAt
);
