
using Microsoft.AspNetCore.SignalR;
using EduSubmit.Grpc;
using Grpc.Net.Client;
using Grpc.Core;
var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. CAU HINH GRPC CLIENT
// ==========================================

// Ket noi den Grading.GrpcService tai cong 5101
builder.Services.AddSingleton(_ =>
    GrpcChannel.ForAddress("http://localhost:5101")
);

// Dang ky Grading gRPC Client
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(
        provider.GetRequiredService<GrpcChannel>()
    )
);

// Dang ky SignalR
builder.Services.AddSignalR();

var app = builder.Build();

// ==========================================
// 2. DU LIEU BAI TAP VA BAI NOP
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

// Danh sach luot nop bai
var submissions = new List<SubmissionDto>();

// Khoa bao ve du lieu khi nhieu tac vu cung truy cap
var submissionsLock = new object();

// ==========================================
// 3. REST API
// ==========================================

// API kiem tra may chu
app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    status = "running",
    chapter = "Chapter 5 - gRPC"
}));

// API lay danh sach bai tap
app.MapGet("/api/assignments", () =>
    Results.Ok(assignments)
);

// API lay chi tiet bai tap
app.MapGet("/api/assignments/{assignmentId:int}",
    (int assignmentId) =>
{
    var assignment = assignments.FirstOrDefault(
        item => item.Id == assignmentId
    );

    return assignment is null
        ? Results.NotFound()
        : Results.Ok(assignment);
});

// API lay thong tin bai nop
app.MapGet("/api/submissions/{submissionId:guid}",
    (Guid submissionId) =>
{
    lock (submissionsLock)
    {
        var submission = submissions.FirstOrDefault(
            item => item.Id == submissionId
        );

        return submission is null
            ? Results.NotFound(new ApiError(
                "SUBMISSION_NOT_FOUND",
                "Khong tim thay luot nop."
            ))
            : Results.Ok(submission);
    }
});

// ==========================================
// 4. API TAO LUOT NOP BAI
// ==========================================

app.MapPost(
    "/api/assignments/{assignmentId:int}/submissions",
    (
        int assignmentId,
        CreateSubmissionRequest request,
        IHubContext<SubmissionHub> hubContext,
        GradingService.GradingServiceClient gradingClient,
        CancellationToken cancellationToken
    ) =>
{
    // Kiem tra bai tap
    var assignment = assignments.FirstOrDefault(
        item => item.Id == assignmentId
    );

    if (assignment is null)
    {
        return Results.NotFound(new ApiError(
            "ASSIGNMENT_NOT_FOUND",
            "Khong tim thay bai tap."
        ));
    }

    // Kiem tra trang thai bai tap
    if (!assignment.IsOpen)
    {
        return Results.BadRequest(new ApiError(
            "ASSIGNMENT_CLOSED",
            "Bai tap da dong nop bai."
        ));
    }

    // Kiem tra thong tin bai nop
    if (string.IsNullOrWhiteSpace(request.StudentCode) ||
        string.IsNullOrWhiteSpace(request.RepositoryUrl))
    {
        return Results.BadRequest(new ApiError(
            "INVALID_SUBMISSION",
            "Thieu ma sinh vien hoac repository."
        ));
    }

    // Tao luot nop bai moi
    var submission = new SubmissionDto(
        Id: Guid.NewGuid(),
        AssignmentId: assignmentId,
        StudentCode: request.StudentCode.Trim(),
        RepositoryUrl: request.RepositoryUrl.Trim(),
        Status: "received",
        ReceivedAt: DateTimeOffset.UtcNow,
        UpdatedAt: DateTimeOffset.UtcNow
    );

    lock (submissionsLock)
    {
        submissions.Add(submission);
    }

    // Bat dau qua trinh cham bai bang gRPC
    _ = SimulateGradingAsync(
    submission.Id,
    submissions,
    submissionsLock,
    hubContext,
    gradingClient,
    cancellationToken
);

    // Tra ket qua tao bai nop ban dau
    return Results.Created(
        $"/api/submissions/{submission.Id}",
        submission
    );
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
    submissionsLock
);

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = graphqlExecutor.Execute(request.Query);

    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

// Khoi dong API
app.Run();


// ==========================================
// 7. GOI DICH VU CHAM BAI GRPC
// ==========================================


static async Task SimulateGradingAsync(
    Guid submissionId,
    List<SubmissionDto> submissions,
    object submissionsLock,
    IHubContext<SubmissionHub> hubContext,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken cancellationToken)
{
    try
    {
        // Cho 1 giay truoc khi bat dau cham
        await Task.Delay(
            TimeSpan.FromSeconds(1),
            cancellationToken
        );

        // Cap nhat trang thai processing
        await UpdateStatusAsync(
            submissionId,
            "processing",
            submissions,
            submissionsLock,
            hubContext
        );

        // Lay thong tin bai nop
        SubmissionDto? submission;

        lock (submissionsLock)
        {
            submission = submissions.FirstOrDefault(
                item => item.Id == submissionId
            );
        }

        if (submission is null)
        {
            return;
        }

        // Tao yeu cau gRPC
        var gradingRequest = new GradeSubmissionRequest
        {
            SubmissionId = submission.Id.ToString(),
            AssignmentId = submission.AssignmentId,
            StudentId = submission.StudentCode,
            AnswerText = submission.RepositoryUrl
        };

        // Goi gRPC voi deadline 10 giay va CancellationToken
        var gradingReply = await gradingClient.GradeSubmissionAsync(
            gradingRequest,
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken
        );

        // Luu ket qua cham bai
        await UpdateGradingResultAsync(
            submissionId,
            gradingReply,
            submissions,
            submissionsLock,
            hubContext
        );
    }
    catch (RpcException ex)
    {
        Console.WriteLine(
            $"Loi gRPC: {ex.StatusCode} - {ex.Status.Detail}"
        );

        await UpdateStatusAsync(
            submissionId,
            "failed",
            submissions,
            submissionsLock,
            hubContext
        );
    }
    catch (OperationCanceledException ex)
    {
        Console.WriteLine(
            $"Yeu cau cham bai bi huy: {ex.Message}"
        );

        await UpdateStatusAsync(
            submissionId,
            "failed",
            submissions,
            submissionsLock,
            hubContext
        );
    }
    catch (Exception ex)
    {
        Console.WriteLine(
            $"Loi khi cham bai: {ex.Message}"
        );

        await UpdateStatusAsync(
            submissionId,
            "failed",
            submissions,
            submissionsLock,
            hubContext
        );
    }
}

// ==========================================
// 8. CAP NHAT KET QUA CHAM BAI
// ==========================================

static async Task UpdateGradingResultAsync(
    Guid submissionId,
    GradeSubmissionReply gradingReply,
    List<SubmissionDto> submissions,
    object submissionsLock,
    IHubContext<SubmissionHub> hubContext)
{
    SubmissionDto? updatedSubmission = null;

    lock (submissionsLock)
    {
        var index = submissions.FindIndex(
            item => item.Id == submissionId
        );

        if (index >= 0)
        {
            updatedSubmission = submissions[index] with
            {
                Status = "graded",
                UpdatedAt = DateTimeOffset.UtcNow,
                Score = gradingReply.Score,
                Feedback = gradingReply.Feedback,
                Grader = gradingReply.Grader
            };

            submissions[index] = updatedSubmission;
        }
    }

    if (updatedSubmission is null)
    {
        return;
    }

    // Tao thong bao trang thai
    var message = new SubmissionStatusMessage(
        updatedSubmission.Id,
        updatedSubmission.Status,
        updatedSubmission.UpdatedAt
    );

    // Gui thong bao SignalR den dung nhom theo doi bai nop
    await hubContext.Clients
        .Group(SubmissionGroups.ForSubmission(submissionId))
        .SendAsync("SubmissionStatusChanged", message);

    Console.WriteLine(
        $"Da cham bai {submissionId}: {gradingReply.Score} diem"
    );
}


// ==========================================
// 9. CAP NHAT TRANG THAI VA GUI SIGNALR
// ==========================================

static async Task UpdateStatusAsync(
    Guid submissionId,
    string status,
    List<SubmissionDto> submissions,
    object submissionsLock,
    IHubContext<SubmissionHub> hubContext)
{
    SubmissionDto? updatedSubmission = null;

    lock (submissionsLock)
    {
        var index = submissions.FindIndex(
            item => item.Id == submissionId
        );

        if (index >= 0)
        {
            updatedSubmission = submissions[index] with
            {
                Status = status,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            submissions[index] = updatedSubmission;
        }
    }

    if (updatedSubmission is null)
    {
        return;
    }

    var message = new SubmissionStatusMessage(
        updatedSubmission.Id,
        updatedSubmission.Status,
        updatedSubmission.UpdatedAt
    );

    await hubContext.Clients
        .Group(SubmissionGroups.ForSubmission(submissionId))
        .SendAsync("SubmissionStatusChanged", message);

    Console.WriteLine(
        $"Bai nop {submissionId} chuyen sang: {status}"
    );
}


// ==========================================
// 10. SIGNALR HUB
// ==========================================

sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(string submissionId)
    {
        return Groups.AddToGroupAsync(
            Context.ConnectionId,
            SubmissionGroups.ForSubmission(submissionId)
        );
    }
}


// ==========================================
// 11. QUAN LY NHOM THEO DOI BAI NOP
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
// 12. CAC DTO
// ==========================================

record AssignmentDto(
    int Id,
    string Title,
    string Description,
    bool IsOpen,
    DateOnly DueDate
);

record CreateSubmissionRequest(
    string StudentCode,
    string RepositoryUrl
);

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
    string? Grader = null
);

record SubmissionStatusMessage(
    Guid SubmissionId,
    string Status,
    DateTimeOffset UpdatedAt
);

record ApiError(
    string Code,
    string Message
);
