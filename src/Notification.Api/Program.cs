
using Microsoft.AspNetCore.SignalR;
using Notification.Api.Hubs;
using Notification.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Dang ky SignalR.
builder.Services.AddSignalR();

// Dang ky kho thong bao.
builder.Services.AddSingleton<NotificationStore>();

// Dang ky tien trinh nen nhan su kien RabbitMQ.
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();

var app = builder.Build();

// Kiem tra dich vu.
app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        service = "Notification.Api",
        status = "running",
        chapter = "Chapter 7 - Event Driven Architecture"
    });
});

// Lay thong bao theo ma bai nop.
app.MapGet(
    "/api/submissions/{submissionId:guid}/notifications",
    (Guid submissionId, NotificationStore store) =>
    {
        var notification = store.Get(submissionId);

        return notification is null
            ? Results.NotFound(new
            {
                message = "Chua co thong bao cho bai nop nay."
            })
            : Results.Ok(notification);
    });

// SignalR Hub.
app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();
