
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

// Dang ky RabbitMQ Producer.
builder.Services.AddSingleton<RabbitMqGradingPublisher>();

// Dang ky SignalR.
builder.Services.AddSignalR();

var app = builder.Build();

// ==========================================
// 1. DU LIEU BAI TAP VA BAI NOP
// ==========================================

var assignments = new List<AssignmentDto>
{
    new(
        1,
        "Bai tap SignalR",
        "Nhan thong bao trang thai bai nop theo thoi gian thuc",
        true,
        new DateOnly(2026, 12, 15)
    ),

    new(
        2,
        "Bai tap REST API",
        "On lai API assignment va submission",
        true,
        new DateOnly(2026, 12, 22)
    )
};

var submissions = new List<SubmissionDto>();
var submissionsLock = new object();

// ==========================================
// 2. REST API
// ==========================================

app.MapGet("/", () =>
    Results.Ok(new
    {
        service = "Submission.Api",
        status = "running",
        chapter = "Chapter 6 - RabbitMQ"
    }));

app.MapGet("/api/assignments", () =>
    Results.Ok(assignments));

app.MapGet("/api/assignments/{assignmentId:int}",
    (int assignmentId) =>
    {
        var assignment = assignments.FirstOrDefault(
            item => item.Id == assignmentId);

        return assignment is null
            ? Results.NotFound()
            : Results.Ok(assignment);
    });

app.MapGet("/api/submissions/{submissionId:guid}",
    (Guid submissionId) =>
    {
        lock (submissionsLock)
        {
            var submission = submissions.FirstOrDefault(
                item => item.Id == submissionId);

            return submission is null
                ? Results.NotFound(new ApiError(
                    "SUBMISSION_NOT_FOUND",
                    "Khong tim thay luot nop."))
                : Results.Ok(submission);
        }
    });

// ==========================================
// 3. TAO BAI NOP VA GUI RABBITMQ
// ==========================================

app.MapPost(
    "/api/assignments/{assignmentId:int}/submissions",
    async (
        int assignmentId,
        CreateSubmissionRequest request,
        RabbitMqGradingPublisher publisher,
        CancellationToken cancellationToken) =>
    {
        // Kiem tra bai tap.
        var assignment = assignments.FirstOrDefault(
            item => item.Id == assignmentId);

        if (assignment is null)
        {
            return Results.NotFound(new ApiError(
                "ASSIGNMENT_NOT_FOUND",
                "Khong tim thay bai tap."));
        }

        // Kiem tra trang thai bai tap.
        if (!assignment.IsOpen)
        {
            return Results.BadRequest(new ApiError(
                "ASSIGNMENT_CLOSED",
                "Bai tap da dong nop bai."));
        }

        // Kiem tra thong tin bai nop.
        if (string.IsNullOrWhiteSpace(request.StudentCode) ||
            string.IsNullOrWhiteSpace(request.RepositoryUrl))
        {
            return Results.BadRequest(new ApiError(
                "INVALID_SUBMISSION",
                "Thieu ma sinh vien hoac repository."));
        }

        // Tao luot nop bai.
        var now = DateTimeOffset.UtcNow;

        var submission = new SubmissionDto(
            Id: Guid.NewGuid(),
            AssignmentId: assignmentId,
            StudentCode: request.StudentCode.Trim(),
            RepositoryUrl: request.RepositoryUrl.Trim(),
            Status: "received",
            ReceivedAt: now,
            UpdatedAt: now
        );

        lock (submissionsLock)
        {
            submissions.Add(submission);
        }

        // Tao thong diep gui vao RabbitMQ.
        var job = new GradingJob
        {
            SubmissionId = submission.Id,
            AssignmentId = submission.AssignmentId,
            StudentCode = submission.StudentCode,
            RepositoryUrl = submission.RepositoryUrl,
            SubmittedAt = submission.ReceivedAt
        };

        try
        {
            // Producer gui thong diep vao queue.
            await publisher.PublishAsync(job, cancellationToken);

            Console.WriteLine(
                $"Da gui bai nop {submission.Id} vao RabbitMQ.");

            // Tra ve 202 Accepted, khong cho Worker cham bai xong.
            return Results.Accepted(
                $"/api/submissions/{submission.Id}",
                submission);
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"Khong gui duoc bai nop vao RabbitMQ: {ex.Message}");

            await UpdateSubmissionAsync(
                submission.Id,
                "failed",
                null,
                null,
                null,
                submissions,
                submissionsLock,
                null);

            return Results.Problem(
                title: "Khong the gui bai nop vao hang doi",
                detail: "Vui long kiem tra RabbitMQ va thu lai.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    });

// ==========================================
// 4. API NHAN KET QUA TU GRADING.WORKER
// ==========================================

app.MapPost(
    "/internal/grading-results",
    async (
        GradingResultRequest request,
        IHubContext<SubmissionHub> hubContext) =>
    {
        if (request.SubmissionId == Guid.Empty)
        {
            return Results.BadRequest(new ApiError(
                "INVALID_SUBMISSION_ID",
                "Ma bai nop khong hop le."));
        }

        if (request.Status is not ("processing" or "graded" or "failed"))
        {
            return Results.BadRequest(new ApiError(
                "INVALID_STATUS",
                "Trang thai bai nop khong hop le."));
        }

        var updated = await UpdateSubmissionAsync(
            request.SubmissionId,
            request.Status,
            request.Score,
            request.Feedback,
            request.Grader,
            submissions,
            submissionsLock,
            hubContext);

        return updated
            ? Results.Ok(new
            {
                message = "Da cap nhat ket qua bai nop.",
                submissionId = request.SubmissionId,
                status = request.Status
            })
            : Results.NotFound(new ApiError(
                "SUBMISSION_NOT_FOUND",
                "Khong tim thay bai nop can cap nhat."));
    });

// ==========================================
// 5. SIGNALR HUB
// ==========================================

app.MapHub<SubmissionHub>("/hubs/submissions");

// ==========================================
// 6. GRAPHQL API
// ==========================================

var graphqlExecutor = new SimpleGraphqlExecutor(
    assignments,
    submissions,
    submissionsLock);

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = graphqlExecutor.Execute(request.Query);

    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

// Khoi dong API.
app.Run();

// ==========================================
// 7. HAM CAP NHAT BAI NOP
// ==========================================

static async Task<bool> UpdateSubmissionAsync(
    Guid submissionId,
    string status,
    int? score,
    string? feedback,
    string? grader,
    List<SubmissionDto> submissions,
    object submissionsLock,
    IHubContext<SubmissionHub>? hubContext)
{
    SubmissionDto? updatedSubmission = null;

    lock (submissionsLock)
    {
        var index = submissions.FindIndex(
            item => item.Id == submissionId);

        if (index >= 0)
        {
            var current = submissions[index];

            updatedSubmission = current with
            {
                Status = status,
                UpdatedAt = DateTimeOffset.UtcNow,
                Score = score ?? current.Score,
                Feedback = feedback ?? current.Feedback,
                Grader = grader ?? current.Grader
            };

            submissions[index] = updatedSubmission;
        }
    }

    if (updatedSubmission is null)
    {
        return false;
    }

    // Gui thong bao SignalR neu co ket noi.
    if (hubContext is not null)
    {
        var message = new SubmissionStatusMessage(
            updatedSubmission.Id,
            updatedSubmission.Status,
            updatedSubmission.UpdatedAt);

        await hubContext.Clients
            .Group(SubmissionGroups.ForSubmission(submissionId))
            .SendAsync("SubmissionStatusChanged", message);
    }

    Console.WriteLine(
        $"Bai nop {submissionId} chuyen sang: {status}");

    return true;
}

// ==========================================
// 8. SIGNALR HUB
// ==========================================

sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(string submissionId)
    {
        return Groups.AddToGroupAsync(
            Context.ConnectionId,
            SubmissionGroups.ForSubmission(submissionId));
    }
}

// ==========================================
// 9. QUAN LY NHOM THEO DOI BAI NOP
// ==========================================

static class SubmissionGroups
{
    public static string ForSubmission(Guid submissionId)
    {
        return ForSubmission(submissionId.ToString());
    }

    public static string ForSubmission(string submissionId)
    {
        return $"submission:{submissionId}";
    }
}

// ==========================================
// 10. CAC DTO
// ==========================================

record AssignmentDto(
    int Id,
    string Title,
    string Description,
    bool IsOpen,
    DateOnly DueDate);

record CreateSubmissionRequest(
    string StudentCode,
    string RepositoryUrl);

record SubmissionDto(
    Guid Id,
    int AssignmentId,
    string StudentCode,
    string RepositoryUrl,
    string Status,
    DateTimeOffset ReceivedAt,
    DateTimeOffset UpdatedAt,
    int? Score = null,
    string? Feedback = null,
    string? Grader = null);

record SubmissionStatusMessage(
    Guid SubmissionId,
    string Status,
    DateTimeOffset UpdatedAt);

record ApiError(
    string Code,
    string Message);

record GradingResultRequest(
    Guid SubmissionId,
    string Status,
    int? Score,
    string? Feedback,
    string? Grader);
