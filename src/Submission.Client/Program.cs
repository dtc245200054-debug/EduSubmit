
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

        if (message.Status == "graded")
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
    RepositoryUrl: "https://example.com/sv001/signalr"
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

// Chờ thông báo graded tối đa 10 giây
var completed = await Task.WhenAny(
    gradedNotification.Task,
    Task.Delay(TimeSpan.FromSeconds(10))
);

if (completed != gradedNotification.Task)
{
    Console.WriteLine("Qua thoi gian cho thong bao graded.");
}

// Đọc lại trạng thái cuối bằng REST API
var latestSubmission =
    await http.GetFromJsonAsync<SubmissionDto>(
        $"/api/submissions/{createdSubmission.Id}"
    );

Console.WriteLine(
    $"Trang thai doc lai bang REST: {latestSubmission?.Status}"
);

Console.WriteLine();
Console.WriteLine("========== GRAPHQL ==========");

var graphqlQuery = """
query {
    assignments {
        id
        title
        dueDate
        submissionCount
    }
}
""";

var graphqlRequest = new
{
    query = graphqlQuery
};

using var graphqlHttpClient = new HttpClient();

try
{
    var graphqlResponse = await graphqlHttpClient.PostAsJsonAsync(
        $"{apiBaseUrl}/graphql",
        graphqlRequest
    );

    var graphqlJson = await graphqlResponse.Content.ReadAsStringAsync();

    Console.WriteLine("Truy van GraphQL:");
    Console.WriteLine(graphqlQuery);

    Console.WriteLine("Ket qua Server tra ve:");

    if (graphqlResponse.IsSuccessStatusCode)
    {
        Console.WriteLine(graphqlJson);
    }
    else
    {
        Console.WriteLine("GraphQL co loi:");
        Console.WriteLine(graphqlJson);
    }
}
catch (HttpRequestException ex)
{
    Console.WriteLine("Khong the ket noi den GraphQL API.");
    Console.WriteLine(ex.Message);
}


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

