
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR.Client;

// Địa chỉ API
var apiBaseUrl = args.Length > 0
    ? args[0].TrimEnd('/')
    : "http://localhost:5000";

// HTTP Client để gọi REST API
using var http = new HttpClient
{
    BaseAddress = new Uri(apiBaseUrl)
};

// Tạo kết nối SignalR
await using var connection = new HubConnectionBuilder()
    .WithUrl($"{apiBaseUrl}/hubs/submissions")
    .WithAutomaticReconnect()
    .Build();

// Đợi khi nhận trạng thái graded
var gradedNotification = new TaskCompletionSource(
    TaskCreationOptions.RunContinuationsAsynchronously
);

// Đăng ký nhận thông báo từ máy chủ
connection.On<SubmissionStatusMessage>(
    "SubmissionStatusChanged",
    message =>
    {
        Console.WriteLine(
            $"Thong bao SignalR: {message.SubmissionId} " +
            $"-> {message.Status} luc {message.UpdatedAt:HH:mm:ss}"
        );

        if (message.Status == "graded" ||
            message.Status == "failed")
        {
            gradedNotification.TrySetResult();
        }
    }
);

// Kết nối tới SignalR Hub
await connection.StartAsync();

Console.WriteLine("Da ket noi SignalR.");

// Lấy danh sách bài tập bằng REST API
var assignments = await http.GetFromJsonAsync<List<AssignmentDto>>(
    "/api/assignments"
);

// Hiển thị danh sách bài tập
Console.WriteLine("\nDANH SACH BAI TAP:");

if (assignments is not null)
{
    foreach (var item in assignments)
    {
        Console.WriteLine(
            $"{item.Id}. {item.Title} - {item.Description}"
        );
    }
}

// Chọn bài tập đầu tiên
var selectedAssignment = assignments?.FirstOrDefault();

if (selectedAssignment is null)
{
    Console.WriteLine("Khong co bai tap nao de nop.");
    return;
}

Console.WriteLine(
    $"\nChon bai tap: {selectedAssignment.Id} - {selectedAssignment.Title}"
);

// Tạo yêu cầu nộp bài
var createRequest = new CreateSubmissionRequest(
    StudentCode: "SV001",
    RepositoryUrl: "https://github.com/student/edusubmit"
);

// Gửi yêu cầu tạo bài nộp bằng REST API
var createResponse = await http.PostAsJsonAsync(
    $"/api/assignments/{selectedAssignment.Id}/submissions",
    createRequest
);

// Kiểm tra phản hồi
if (createResponse.StatusCode != HttpStatusCode.Created)
{
    await PrintApiErrorAsync(createResponse);
    return;
}

// Đọc kết quả trả về
var createdSubmission =
    await createResponse.Content.ReadFromJsonAsync<SubmissionDto>();

if (createdSubmission is null)
{
    Console.WriteLine("Khong doc duoc phan hoi tao luot nop.");
    return;
}

Console.WriteLine($"\nDa tao luot nop: {createdSubmission.Id}");

Console.WriteLine(
    $"Trang thai REST ban dau: {createdSubmission.Status}"
);

// Đăng ký theo dõi bài nộp vừa tạo
await connection.InvokeAsync(
    "WatchSubmission",
    createdSubmission.Id.ToString()
);

Console.WriteLine("Dang cho thong bao trang thai tu may chu...");

// Chờ thông báo graded hoặc failed tối đa 15 giây
var completed = await Task.WhenAny(
    gradedNotification.Task,
    Task.Delay(TimeSpan.FromSeconds(15))
);

if (completed != gradedNotification.Task)
{
    Console.WriteLine("Qua thoi gian cho thong bao tu may chu.");
}

// Đọc lại trạng thái cuối bằng REST API
var latestSubmission =
    await http.GetFromJsonAsync<SubmissionDto>(
        $"/api/submissions/{createdSubmission.Id}"
    );

Console.WriteLine("\nKET QUA BAI NOP:");

Console.WriteLine(
    $"Ma bai nop: {latestSubmission?.Id}"
);

Console.WriteLine(
    $"Trang thai: {latestSubmission?.Status}"
);

Console.WriteLine(
    $"Diem cham bai: {latestSubmission?.Score}"
);

Console.WriteLine(
    $"Nhan xet: {latestSubmission?.Feedback}"
);

Console.WriteLine(
    $"Dich vu cham bai: {latestSubmission?.Grader}"
);

// Hàm hiển thị lỗi API
static async Task PrintApiErrorAsync(
    HttpResponseMessage response)
{
    var error = await response.Content.ReadFromJsonAsync<ApiError>();

    Console.WriteLine(
        $"{(int)response.StatusCode} {response.StatusCode}: " +
        $"{error?.Code} - {error?.Message}"
    );
}

// Các DTO
record AssignmentDto(
    int Id,
    string Title,
    string Description,
    bool IsOpen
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
