
namespace EduSubmit.Contracts;

public sealed record GradingJob
{
    public Guid SubmissionId { get; init; }

    public int AssignmentId { get; init; }

    public string StudentCode { get; init; } = string.Empty;

    public string RepositoryUrl { get; init; } = string.Empty;

    public DateTimeOffset SubmittedAt { get; init; }
}
