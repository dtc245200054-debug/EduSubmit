
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// 1. Danh sach bai tap
var assignments = new List<AssignmentDto>
{
    new(
        1,
        "Bai tap REST API",
        "Thiet ke endpoint assignment va submission",
        true
    ),
    new(
        2,
        "Bai tap Client",
        "Viet console client goi API va xu ly ket qua",
        true
    )
};

// 2. Danh sach luot nop bai
var submissions = new List<SubmissionDto>();

// 3. Kiem tra trang thai API
app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        service = "Submission.Api",
        status = "running"
    });
});

// 4. GET: Lay danh sach bai tap
app.MapGet("/api/assignments", () =>
{
    return Results.Ok(assignments);
});

// 5. GET: Lay chi tiet mot bai tap
app.MapGet("/api/assignments/{assignmentId:int}",
    (int assignmentId) =>
{
    var assignment = assignments.FirstOrDefault(
        item => item.Id == assignmentId
    );

    if (assignment is null)
    {
        return Results.NotFound(
            new ApiError(
                "ASSIGNMENT_NOT_FOUND",
                "Khong tim thay bai tap."
            )
        );
    }

    return Results.Ok(assignment);
});

// 6. POST: Tao luot nop bai
app.MapPost(
    "/api/assignments/{assignmentId:int}/submissions",
    (int assignmentId, CreateSubmissionRequest request) =>
{
    var assignment = assignments.FirstOrDefault(
        item => item.Id == assignmentId
    );

    // Kiem tra bai tap
    if (assignment is null)
    {
        return Results.NotFound(
            new ApiError(
                "ASSIGNMENT_NOT_FOUND",
                "Khong tim thay bai tap."
            )
        );
    }

    // Kiem tra trang thai bai tap
    if (!assignment.IsOpen)
    {
        return Results.BadRequest(
            new ApiError(
                "ASSIGNMENT_CLOSED",
                "Bai tap da dong nop bai."
            )
        );
    }

    // Kiem tra du lieu dau vao
    if (
        string.IsNullOrWhiteSpace(request.StudentCode) ||
        string.IsNullOrWhiteSpace(request.RepositoryUrl)
    )
    {
        return Results.BadRequest(
            new ApiError(
                "INVALID_SUBMISSION",
                "Thieu ma sinh vien hoac repository."
            )
        );
    }

    // Tao luot nop moi
    var submission = new SubmissionDto(
        Id: Guid.NewGuid(),
        AssignmentId: assignmentId,
        StudentCode: request.StudentCode.Trim(),
        RepositoryUrl: request.RepositoryUrl.Trim(),
        Status: "received",
        ReceivedAt: DateTimeOffset.UtcNow
    );

    submissions.Add(submission);

    // Tra ve HTTP 201 Created
    return Results.Created(
        $"/api/submissions/{submission.Id}",
        submission
    );
});

// 7. GET: Doc chi tiet mot luot nop
app.MapGet("/api/submissions/{submissionId:guid}",
    (Guid submissionId) =>
{
    var submission = submissions.FirstOrDefault(
        item => item.Id == submissionId
    );

    if (submission is null)
    {
        return Results.NotFound(
            new ApiError(
                "SUBMISSION_NOT_FOUND",
                "Khong tim thay luot nop."
            )
        );
    }

    return Results.Ok(submission);
});

app.Run();

// DTO bai tap
record AssignmentDto(
    int Id,
    string Title,
    string Description,
    bool IsOpen
);

// DTO yeu cau tao bai nop
record CreateSubmissionRequest(
    string StudentCode,
    string RepositoryUrl
);

// DTO ket qua bai nop
record SubmissionDto(
    Guid Id,
    int AssignmentId,
    string StudentCode,
    string RepositoryUrl,
    string Status,
    DateTimeOffset ReceivedAt
);

// DTO thong bao loi
record ApiError(
    string Code,
    string Message
);
