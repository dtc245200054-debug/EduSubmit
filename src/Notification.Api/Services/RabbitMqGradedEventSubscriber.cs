
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using Notification.Api.Hubs;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notification.Api.Services;

public sealed class RabbitMqGradedEventSubscriber : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly NotificationStore _store;
    private readonly IHubContext<SubmissionHub> _hubContext;
    private readonly ILogger<RabbitMqGradedEventSubscriber> _logger;

    public RabbitMqGradedEventSubscriber(
        IConfiguration configuration,
        NotificationStore store,
        IHubContext<SubmissionHub> hubContext,
        ILogger<RabbitMqGradedEventSubscriber> logger)
    {
        _configuration = configuration;
        _store = store;
        _hubContext = hubContext;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _configuration["RabbitMQ:HostName"]
                ?? "localhost",

            UserName = _configuration["RabbitMQ:UserName"]
                ?? "guest",

            Password = _configuration["RabbitMQ:Password"]
                ?? "guest"
        };

        await using var connection =
            await factory.CreateConnectionAsync(stoppingToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: stoppingToken);

        // Khai bao Topic Exchange.
        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        // Tao Queue rieng cho Notification.Api.
        await channel.QueueDeclareAsync(
            queue: MessagingNames.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // Ket noi Queue voi Exchange.
        await channel.QueueBindAsync(
            queue: MessagingNames.NotificationQueue,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            cancellationToken: stoppingToken);

        // Moi lan nhan toi da mot thong diep chua ACK.
        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(
                    eventArgs.Body.ToArray());

                var gradedEvent =
                    JsonSerializer.Deserialize<SubmissionGradedEvent>(json);

                if (gradedEvent is null ||
                    gradedEvent.SubmissionId == Guid.Empty)
                {
                    _logger.LogWarning(
                        "Thong diep SubmissionGraded khong hop le.");

                    await channel.BasicNackAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        cancellationToken: stoppingToken);

                    return;
                }

                // Luu thong bao.
                _store.Save(gradedEvent);

                var notification = new SubmissionNotification(
                    gradedEvent.SubmissionId,
                    gradedEvent.StudentCode,
                    gradedEvent.Score,
                    gradedEvent.Status,
                    gradedEvent.GradedAt
                );

                // Gui thong bao den dung nhom SignalR.
                await _hubContext.Clients
                    .Group(SubmissionGroups.ForSubmission(
                        gradedEvent.SubmissionId))
                    .SendAsync(
                        "SubmissionGraded",
                        notification,
                        stoppingToken);

                _logger.LogInformation(
                    "Da gui thong bao bai nop {SubmissionId}, diem {Score}",
                    gradedEvent.SubmissionId,
                    gradedEvent.Score);

                // Chi ACK sau khi da luu va gui thong bao.
                await channel.BasicAckAsync(
                    eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Loi khi xu ly su kien ch am bai.");

                await channel.BasicNackAsync(
                    eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "Notification.Api dang lang nghe {QueueName}",
            MessagingNames.NotificationQueue);

        await Task.Delay(
            Timeout.InfiniteTimeSpan,
            stoppingToken);
    }
}
