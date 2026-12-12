
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

public sealed class RabbitMqGradingPublisher
{
    private const string QueueName = "edusubmit.grading.jobs";

    private readonly ConnectionFactory _factory;

    public RabbitMqGradingPublisher()
    {
        var hostName =
            Environment.GetEnvironmentVariable("RabbitMQ__HostName")
            ?? "localhost";

        _factory = new ConnectionFactory
        {
            HostName = hostName,
            UserName = Environment.GetEnvironmentVariable("RabbitMQ__UserName")
                ?? "guest",
            Password = Environment.GetEnvironmentVariable("RabbitMQ__Password")
                ?? "guest"
        };
    }

    public async Task PublishAsync(
        GradingJob job,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            await _factory.CreateConnectionAsync(cancellationToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var message = JsonSerializer.SerializeToUtf8Bytes(job);

        var properties = new BasicProperties
        {
            DeliveryMode = DeliveryModes.Persistent
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: true,
            basicProperties: properties,
            body: message,
            cancellationToken: cancellationToken);
        
        Console.WriteLine(
            $"Da dua bai nop {job.SubmissionId} vao RabbitMQ.");
    }
}
