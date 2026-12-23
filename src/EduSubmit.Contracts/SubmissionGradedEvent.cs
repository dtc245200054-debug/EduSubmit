
namespace EduSubmit.Contracts;

public sealed record SubmissionGradedEvent
{
    public Guid SubmissionId { get; init; }

    public int AssignmentId { get; init; }

    public string StudentCode { get; init; } = string.Empty;

    public int Score { get; init; }

    public string Status { get; init; } = "graded";

    public DateTimeOffset GradedAt { get; init; }
}
