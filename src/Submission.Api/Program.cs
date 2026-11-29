
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Danh sách bài tập mẫu
var assignments = new List<Assignment>
{
    new Assignment
    {
        Id = 1,
        Title = "Bai tap lap trinh C#",
        Description = "Xay dung ung dung quan ly sinh vien",
        DueDate = DateTime.Now.AddDays(7)
    },
    new Assignment
    {
        Id = 2,
        Title = "Bai tap ASP.NET Core",
        Description = "Xay dung Web API",
        DueDate = DateTime.Now.AddDays(14)
    },
    new Assignment
    {
        Id = 3,
        Title = "Bai tap He thong phan tan",
        Description = "Xay dung he thong trao doi thong diep",
        DueDate = DateTime.Now.AddDays(21)
    }
};

// Danh sách bài nộp tạm thời
var submissions = new List<Submission>();

// API kiểm tra trạng thái hệ thống
app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        service = "Submission.Api",
        status = "Running",
        message = "He thong tiep nhan bai nop dang hoat dong"
    });
});

// API 1: Lấy danh sách bài tập
app.MapGet("/assignments", () =>
{
    return Results.Ok(assignments);
});

// API 2: Sinh viên nộp bài
app.MapPost("/assignments/{id:int}/submissions",
    (int id, CreateSubmissionRequest request) =>
{
    var assignment = assignments.FirstOrDefault(a => a.Id == id);

    if (assignment == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay bai tap"
        });
    }

    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new
        {
            message = "Ma sinh vien khong duoc de trong"
        });
    }

    if (!Uri.TryCreate(
        request.RepositoryUrl,
        UriKind.Absolute,
        out var repositoryUri)
        || (repositoryUri.Scheme != Uri.UriSchemeHttps
            && repositoryUri.Scheme != Uri.UriSchemeHttp))
    {
        return Results.BadRequest(new
        {
            message = "Duong dan bai nop khong hop le"
        });
    }

    var submission = new Submission
    {
        Id = Guid.NewGuid(),
        AssignmentId = id,
        StudentId = request.StudentId,
        RepositoryUrl = request.RepositoryUrl,
        SubmittedAt = DateTime.Now,
        Status = "Submitted",
        Score = null,
        Feedback = null
    };

    submissions.Add(submission);

    return Results.Created(
        $"/submissions/{submission.Id}",
        submission
    );
});

// API 3: Tra cứu một bài nộp
app.MapGet("/submissions/{id:guid}", (Guid id) =>
{
    var submission = submissions.FirstOrDefault(s => s.Id == id);

    if (submission == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay bai nop"
        });
    }

    return Results.Ok(submission);
});

// API 4: Tra cứu danh sách bài nộp của sinh viên
app.MapGet("/students/{studentId}/submissions",
    (string studentId) =>
{
    var result = submissions
        .Where(s => s.StudentId == studentId)
        .ToList();

    return Results.Ok(result);
});

app.Run();

// Các lớp dữ liệu
public class Assignment
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime DueDate { get; set; }
}

public class CreateSubmissionRequest
{
    public string StudentId { get; set; } = "";
    public string RepositoryUrl { get; set; } = "";
}

public class Submission
{
    public Guid Id { get; set; }
    public int AssignmentId { get; set; }
    public string StudentId { get; set; } = "";
    public string RepositoryUrl { get; set; } = "";
    public DateTime SubmittedAt { get; set; }
    public string Status { get; set; } = "";
    public double? Score { get; set; }
    public string? Feedback { get; set; }
}
