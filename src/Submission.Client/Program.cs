
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = args.Length > 0
    ? args[0].TrimEnd('/')
    : "http://localhost:5000";

var notificationApiUrl = args.Length > 1
    ? args[1].TrimEnd('/')
    : "http://localhost:5300";

// HTTP Client ket noi Submission.Api.
using var http = new HttpClient
{
    BaseAddress = new Uri(submissionApiUrl)
};

// SignalR ket noi Notification.Api.
await using var connection = new HubConnectionBuilder()
    .WithUrl($"{notificationApiUrl}/hubs/submissions")
    .WithAutomaticReconnect()
    .Build();

// Tao doi tuong cho biet khi nao da nhan ket qua.
var gradedNotification = new TaskCompletionSource(
    TaskCreationOptions.RunContinuationsAsynchronously);

// Dang ky nhan su kien SubmissionGraded.
connection.On<SubmissionNotification>(
    "SubmissionGraded",
    notification =>
    {
        Console.WriteLine();
        Console.WriteLine("======================================");
        Console.WriteLine("      NHAN THONG BAO TU SIGNALR      ");
        Console.WriteLine("======================================");

        Console.WriteLine(
            $"Ma bai nop: {notification.SubmissionId}");

        Console.WriteLine(
            $"Ma sinh vien: {notification.StudentCode}");

        Console.WriteLine(
            $"Diem: {notification.Score}");

        Console.WriteLine(
            $"Trang thai: {notification.Status}");

        Console.WriteLine(
            $"Thoi gian cham: {notification.GradedAt}");

        gradedNotification.TrySetResult();
    });

// Ket noi Notification.Api.
await connection.StartAsync();

Console.WriteLine(
    "Da ket noi Notification.Api qua SignalR.");

// Lay danh sach bai tap.
var assignments = await http.GetFromJsonAsync<List<AssignmentDto>>(
    "/api/assignments");

if (assignments is null || assignments.Count == 0)
{
    Console.WriteLine("Khong co bai tap de nop.");
    return;
}

Console.WriteLine();
Console.WriteLine("DANH SACH BAI TAP:");

foreach (var item in assignments)
{
    Console.WriteLine(
        $"{item.Id}. {item.Title} - {item.Description}");
}

// Chon bai tap dau tien.
var selectedAssignment = assignments[0];

Console.WriteLine();
Console.WriteLine(
    $"Chon bai tap: {selectedAssignment.Id} - {selectedAssignment.Title}");

// Tao yeu cau nop bai.
var createRequest = new CreateSubmissionRequest(
    StudentCode: "DTC245200054",
    RepositoryUrl: "https://github.com/student/edusubmit"
);

// Gui bai nop den Submission.Api.
using var createResponse = await http.PostAsJsonAsync(
    $"/api/assignments/{selectedAssignment.Id}/submissions",
    createRequest);

// API cua chung ta tra ve 202 Accepted.
if (createResponse.StatusCode != HttpStatusCode.Accepted)
{
    Console.WriteLine(
        $"Khong tao duoc bai nop: {(int)createResponse.StatusCode}");

    Console.WriteLine(
        await createResponse.Content.ReadAsStringAsync());

    return;
}

var createdSubmission =
    await createResponse.Content.ReadFromJsonAsync<SubmissionDto>();

if (createdSubmission is null)
{
    Console.WriteLine("Khong doc duoc thong tin bai nop.");
    return;
}

Console.WriteLine();
Console.WriteLine(
    $"Da gui bai nop: {createdSubmission.Id}");

Console.WriteLine(
    $"Trang thai ban dau: {createdSubmission.Status}");

// Dang ky nhom theo doi bai nop tren Notification.Api.
await connection.InvokeAsync(
    "WatchSubmission",
    createdSubmission.Id.ToString());

Console.WriteLine();
Console.WriteLine(
    "Dang cho Notification.Api gui ket qua qua SignalR...");

// Cho ket qua toi da 20 giay.
var completed = await Task.WhenAny(
    gradedNotification.Task,
    Task.Delay(TimeSpan.FromSeconds(20)));

if (completed != gradedNotification.Task)
{
    Console.WriteLine(
        "Het thoi gian cho thong bao. Hay kiem tra Notification.Api va RabbitMQ.");
}

// Doc lai ket qua tu Submission.Api.
var latestSubmission =
    await http.GetFromJsonAsync<SubmissionDto>(
        $"/api/submissions/{createdSubmission.Id}");

Console.WriteLine();
Console.WriteLine("KET QUA BAI NOP:");

Console.WriteLine(
    $"Ma bai nop: {latestSubmission?.Id}");

Console.WriteLine(
    $"Trang thai: {latestSubmission?.Status}");

Console.WriteLine(
    $"Diem: {latestSubmission?.Score}");

Console.WriteLine(
    $"Nhan xet: {latestSubmission?.Feedback}");

Console.WriteLine(
    $"Dich vu cham bai: {latestSubmission?.Grader}");

// DTO.
record AssignmentDto(
    int Id,
    string Title,
    string Description,
    bool IsOpen);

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

record SubmissionNotification(
    Guid SubmissionId,
    string StudentCode,
    int Score,
    string Status,
    DateTimeOffset GradedAt);
