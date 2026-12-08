
using Grading.GrpcService.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình cổng gRPC sử dụng HTTP/2
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5101, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// Đăng ký dịch vụ gRPC
builder.Services.AddGrpc();

var app = builder.Build();

// Đăng ký GradingService
app.MapGrpcService<GradingServiceImpl>();

app.MapGet("/", () =>
    "EduSubmit Grading gRPC Service is running.");

app.Run();
