
using System.Net.Http.Json;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "edusubmit.grading.jobs";

var hostName =
    Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

var apiBaseUrl =
    Environment.GetEnvironmentVariable("SubmissionApi__BaseUrl")
    ?? "http://localhost:5000";

var factory = new ConnectionFactory
{
    HostName = hostName,
    UserName = Environment.GetEnvironmentVariable("RabbitMQ__UserName")
        ?? "guest",
    Password = Environment.GetEnvironmentVariable("RabbitMQ__Password")
        ?? "guest"
};

using var httpClient = new HttpClient
{
    BaseAddress = new Uri(apiBaseUrl)
};

Console.WriteLine("======================================");
Console.WriteLine("       EDUSUBMIT GRADING WORKER       ");
Console.WriteLine("======================================");
Console.WriteLine($"RabbitMQ: {hostName}");
Console.WriteLine($"Submission API: {apiBaseUrl}");

await using var connection =
    await factory.CreateConnectionAsync();

await using var channel =
    await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(
    prefetchSize: 0,
    prefetchCount: 1,
    global: false);

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var job = JsonSerializer.Deserialize<GradingJob>(
            eventArgs.Body.ToArray());

        if (job is null || job.SubmissionId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Thong diep bai nop khong hop le.");
        }

        Console.WriteLine();
        Console.WriteLine($"Nhan bai nop: {job.SubmissionId}");
        Console.WriteLine($"Sinh vien: {job.StudentCode}");
        Console.WriteLine($"Bai tap: {job.AssignmentId}");

        // Thong bao API chuyen trang thai sang processing.
        await SendResultAsync(
            httpClient,
            job.SubmissionId,
            "processing",
            null,
            null,
            null);

        Console.WriteLine("Dang cham bai...");

        await Task.Delay(TimeSpan.FromSeconds(3));

        // Ket qua cham bai mo phong phuc vu bai thuc hanh.
        var score = 85;
        var feedback =
            "Da nhan duoc lien ket bai nop. Bai nop dat yeu cau co ban.";
        var grader = "EduSubmit RabbitMQ Worker";

        // Gui ket qua ve Submission.Api.
        await SendResultAsync(
            httpClient,
            job.SubmissionId,
            "graded",
            score,
            feedback,
            grader);

        Console.WriteLine(
            $"Da cham xong bai {job.SubmissionId}: {score} diem.");

        // Xac nhan da xu ly thanh cong thong diep.
        await channel.BasicAckAsync(
            eventArgs.DeliveryTag,
            multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi xu ly bai nop: {ex.Message}");

        // Dua thong diep tro lai hang doi neu xu ly that bai.
        await channel.BasicNackAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            requeue: true);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine();
Console.WriteLine($"Worker dang lang nghe queue: {queueName}");
Console.WriteLine("Nhan Ctrl+C de dung Worker.");

await Task.Delay(Timeout.Infinite);

static async Task SendResultAsync(
    HttpClient httpClient,
    Guid submissionId,
    string status,
    int? score,
    string? feedback,
    string? grader)
{
    var result = new
    {
        SubmissionId = submissionId,
        Status = status,
        Score = score,
        Feedback = feedback,
        Grader = grader
    };

    using var response = await httpClient.PostAsJsonAsync(
        "/internal/grading-results",
        result);

    response.EnsureSuccessStatusCode();
}
