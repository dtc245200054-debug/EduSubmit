
using System.Net.Http.Json;

var baseUrl = args.Length > 0
    ? args[0]
    : "http://localhost:5000";

using var client = new HttpClient
{
    BaseAddress = new Uri(baseUrl)
};

try
{
    Console.WriteLine("================================");
    Console.WriteLine(" HE THONG NOP BAI EDU SUBMIT");
    Console.WriteLine("================================");

    // 1. Kiểm tra trạng thái API
    var health = await client.GetFromJsonAsync<HealthResponse>("/");

    Console.WriteLine("\nTrang thai API: " + health?.Status);

    // 2. Lấy danh sách bài tập
    var assignments = await client
        .GetFromJsonAsync<List<AssignmentDto>>("/assignments");

    Console.WriteLine("\nDANH SACH BAI TAP:");

    if (assignments == null || assignments.Count == 0)
    {
        Console.WriteLine("Khong co bai tap.");
        return;
    }

    foreach (var assignment in assignments)
    {
        Console.WriteLine(
            $"{assignment.Id}. {assignment.Title}"
        );
    }

    // 3. Nộp bài cho bài tập đầu tiên
    var selectedAssignment = assignments[0];

    var request = new CreateSubmissionRequest
    {
        StudentId = "SV001",
        RepositoryUrl = "https://github.com/student/bai-tap-1"
    };

    var response = await client.PostAsJsonAsync(
        $"/assignments/{selectedAssignment.Id}/submissions",
        request
    );

    Console.WriteLine("\nKET QUA NOP BAI:");

    if (!response.IsSuccessStatusCode)
    {
        Console.WriteLine("Nop bai that bai: " + response.StatusCode);
        Console.WriteLine(await response.Content.ReadAsStringAsync());
        return;
    }

    var submission = await response.Content
        .ReadFromJsonAsync<SubmissionDto>();

    Console.WriteLine("Ma bai nop: " + submission?.Id);
    Console.WriteLine("Ma sinh vien: " + submission?.StudentId);
    Console.WriteLine("Trang thai: " + submission?.Status);

    // 4. Tra cứu bài nộp của sinh viên
    var studentSubmissions = await client
        .GetFromJsonAsync<List<SubmissionDto>>(
            "/students/SV001/submissions"
        );

    Console.WriteLine("\nDANH SACH BAI NOP CUA SV001:");

    if (studentSubmissions != null)
    {
        foreach (var item in studentSubmissions)
        {
            Console.WriteLine(
                $"Bai tap: {item.AssignmentId} - Trang thai: {item.Status}"
            );
        }
    }
}
catch (HttpRequestException)
{
    Console.WriteLine("Khong ket noi duoc Submission API.");
    Console.WriteLine("Hay kiem tra API da duoc khoi dong chua.");
}
catch (Exception ex)
{
    Console.WriteLine("Loi: " + ex.Message);
}

public class HealthResponse
{
    public string Service { get; set; } = "";
    public string Status { get; set; } = "";
}

public class AssignmentDto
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

public class SubmissionDto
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
