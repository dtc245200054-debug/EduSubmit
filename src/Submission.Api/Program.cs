
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

// Đăng ký dịch vụ SignalR
builder.Services.AddSignalR();

var app = builder.Build();

// Danh sách bài tập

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

// Danh sách bài nộp
var submissions = new List<SubmissionDto>();

// Khóa bảo vệ dữ liệu khi nhiều tác vụ cùng truy cập
var submissionsLock = new object();

// API kiểm tra máy chủ
app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    status = "running",
    chapter = "Chapter 3 - SignalR"
}));

// API lấy danh sách bài tập
app.MapGet("/api/assignments", () =>
    Results.Ok(assignments));

// API lấy chi tiết bài tập
app.MapGet("/api/assignments/{assignmentId:int}",
    (int assignmentId) =>
{
    var assignment = assignments.FirstOrDefault(
        item => item.Id == assignmentId);

    return assignment is null
        ? Results.NotFound()
        : Results.Ok(assignment);
});

// API lấy thông tin bài nộp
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

// API tạo lượt nộp bài
app.MapPost("/api/assignments/{assignmentId:int}/submissions",
    (int assignmentId,
     CreateSubmissionRequest request,
     IHubContext<SubmissionHub> hubContext) =>
{
    var assignment = assignments.FirstOrDefault(
        item => item.Id == assignmentId);

    if (assignment is null)
    {
        return Results.NotFound(new ApiError(
            "ASSIGNMENT_NOT_FOUND",
            "Khong tim thay bai tap."));
    }

    if (!assignment.IsOpen)
    {
        return Results.BadRequest(new ApiError(
            "ASSIGNMENT_CLOSED",
            "Bai tap da dong nop bai."));
    }

    if (string.IsNullOrWhiteSpace(request.StudentCode) ||
        string.IsNullOrWhiteSpace(request.RepositoryUrl))
    {
        return Results.BadRequest(new ApiError(
            "INVALID_SUBMISSION",
            "Thieu ma sinh vien hoac repository."));
    }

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

    // Bắt đầu mô phỏng quá trình chấm bài
    _ = SimulateGradingAsync(
        submission.Id,
        submissions,
        submissionsLock,
        hubContext
    );

    return Results.Created(
        $"/api/submissions/{submission.Id}",
        submission
    );
});

// Đăng ký SignalR Hub
app.MapHub<SubmissionHub>("/hubs/submissions");
// GraphQL endpoint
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
app.Run();


// Mô phỏng quá trình chấm bài
static async Task SimulateGradingAsync(
    Guid submissionId,
    List<SubmissionDto> submissions,
    object submissionsLock,
    IHubContext<SubmissionHub> hubContext)
{
    // Chờ 1 giây
    await Task.Delay(TimeSpan.FromSeconds(1));

    // Chuyển trạng thái sang processing
    await UpdateStatusAsync(
        submissionId,
        "processing",
        submissions,
        submissionsLock,
        hubContext
    );

    // Chờ 2 giây
    await Task.Delay(TimeSpan.FromSeconds(2));

    // Chuyển trạng thái sang graded
    await UpdateStatusAsync(
        submissionId,
        "graded",
        submissions,
        submissionsLock,
        hubContext
    );
}


// Cập nhật trạng thái và gửi thông báo SignalR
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
            item => item.Id == submissionId);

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

    // Chỉ gửi thông báo đến đúng nhóm đang theo dõi bài nộp
    await hubContext.Clients
        .Group(SubmissionGroups.ForSubmission(submissionId))
        .SendAsync("SubmissionStatusChanged", message);
}


// SignalR Hub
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


// Quản lý nhóm theo mã bài nộp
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


// Các DTO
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
    DateTimeOffset UpdatedAt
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
