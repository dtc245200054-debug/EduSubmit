# EduSubmit – Hệ thống nộp bài và chấm bài tự động

EduSubmit là hệ thống mô phỏng quy trình nộp bài, xử lý chấm bài bất đồng bộ và gửi thông báo kết quả. Dự án được xây dựng bằng **C# / .NET 10**, sử dụng **ASP.NET Core**, **RabbitMQ**, **gRPC**, **SignalR** và **Docker**.

> **Lưu ý:** Chức năng chấm điểm hiện tại là mô phỏng. Grading Worker trả về kết quả mẫu (85 điểm), chưa thực hiện chấm mã nguồn tự động thực tế.

## 1. Mục tiêu dự án

- Quản lý danh sách bài tập và tiếp nhận bài nộp thông qua REST API.
- Đưa yêu cầu chấm bài vào RabbitMQ để xử lý bất đồng bộ.
- Grading Worker nhận công việc, mô phỏng quá trình chấm và cập nhật kết quả.
- Phát sự kiện khi bài nộp được chấm xong.
- Notification API nhận sự kiện và cung cấp thông báo.
- Sử dụng SignalR để hỗ trợ cập nhật trạng thái theo thời gian thực.
- Có dịch vụ gRPC minh họa giao tiếp giữa các dịch vụ.

## 2. Công nghệ sử dụng

| Công nghệ | Vai trò |
|---|---|
| C# / .NET 10 | Ngôn ngữ và nền tảng phát triển |
| ASP.NET Core Minimal API | Xây dựng API |
| RabbitMQ | Hàng đợi xử lý bài nộp và truyền sự kiện |
| gRPC / Protocol Buffers | Giao tiếp RPC |
| SignalR | Cập nhật trạng thái theo thời gian thực |
| Docker / Docker Compose | Đóng gói và chạy các dịch vụ |
| Git / GitHub | Quản lý mã nguồn |

## 3. Kiến trúc hệ thống

```text
Sinh viên
   |
   v
Submission.Client
   |
   v
Submission.Api
   | REST API: tiếp nhận bài nộp
   | SignalR: /hubs/submissions
   |
   v
RabbitMQ - Grading Queue
   |
   v
Grading.Worker
   | Xử lý yêu cầu chấm bài
   | Gửi kết quả về Submission.Api
   | Phát sự kiện SubmissionGraded
   v
RabbitMQ - Topic Exchange
   |
   v
Notification.Api
   | Nhận sự kiện bài đã chấm
   | Lưu và cung cấp thông báo
   | SignalR Hub
   v
Sinh viên theo dõi kết quả
```

Ngoài luồng RabbitMQ, dự án có **Grading.GrpcService** cung cấp RPC `GradeSubmission` trên cổng 5101 khi chạy độc lập.

## 4. Cấu trúc thư mục

```text
EduSubmit/
├── docker/
│   ├── Grading.Worker.Dockerfile
│   ├── Notification.Api.Dockerfile
│   ├── Submission.Api.Dockerfile
│   └── Submission.Client.Dockerfile
├── src/
│   ├── EduSubmit.Contracts/
│   ├── Grading.GrpcService/
│   │   ├── Protos/
│   │   │   └── grading.proto
│   │   └── Services/
│   ├── Grading.Worker/
│   ├── Notification.Api/
│   │   ├── Hubs/
│   │   └── Services/
│   ├── Submission.Api/
│   └── Submission.Client/
├── compose.yaml
├── EduSubmit.slnx
└── README.md
```

## 5. Yêu cầu môi trường

- Windows, Linux hoặc macOS.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) hoặc Docker Engine có Docker Compose.
- Git.

## 6. Cài đặt và chạy dự án

### Bước 1: Clone repository

```bash
git clone https://github.com/dtc245200054-debug/EduSubmit.git
cd EduSubmit
```

### Bước 2: Restore và build solution

```bash
dotnet restore ./EduSubmit.slnx
dotnet build ./EduSubmit.slnx
```

### Bước 3: Chạy hệ thống bằng Docker Compose

Đảm bảo Docker đang chạy, sau đó thực hiện:

```bash
docker compose up -d --build
```

Kiểm tra trạng thái container:

```bash
docker compose ps
```

Xem log:

```bash
docker compose logs -f
```

Dừng hệ thống:

```bash
docker compose down
```

Chạy thêm Submission.Client theo profile `client`:

```bash
docker compose --profile client run --rm submission-client
```

### Bước 4: Địa chỉ các dịch vụ

Theo cấu hình `compose.yaml` hiện tại:

| Dịch vụ | Địa chỉ |
|---|---|
| Submission API | http://localhost:5200 |
| Notification API | http://localhost:5300 |
| RabbitMQ AMQP | localhost:5673 |
| RabbitMQ Management UI | http://localhost:15673 |

Grading.GrpcService được cấu hình chạy độc lập tại `localhost:5101` qua HTTP/2 và hiện chưa được khai báo thành service trong `compose.yaml`.

Thông tin đăng nhập RabbitMQ được cấu hình trong `compose.yaml`. Không sử dụng mật khẩu mẫu trong môi trường triển khai thực tế; hãy chuyển thông tin nhạy cảm sang biến môi trường hoặc secret và thay đổi mật khẩu trước khi triển khai.

## 7. Các API chính

### Submission API

| Phương thức | Endpoint | Chức năng |
|---|---|---|
| GET | `/` | Kiểm tra trạng thái Submission API |
| GET | `/api/assignments` | Lấy danh sách bài tập |
| GET | `/api/assignments/{assignmentId}` | Lấy thông tin một bài tập |
| POST | `/api/assignments/{assignmentId}/submissions` | Gửi bài nộp |
| GET | `/api/submissions/{submissionId}` | Xem trạng thái và kết quả bài nộp |
| POST | `/internal/grading-results` | Endpoint nội bộ nhận kết quả từ Worker |
| POST | `/graphql` | Endpoint GraphQL |
| SignalR | `/hubs/submissions` | Theo dõi cập nhật bài nộp |

### Notification API

| Phương thức | Endpoint | Chức năng |
|---|---|---|
| GET | `/` | Kiểm tra trạng thái Notification API |
| GET | `/api/submissions/{submissionId}/notifications` | Lấy thông báo của bài nộp |
| SignalR | `/hubs/submissions` | Hub thông báo |

## 8. Ví dụ gửi bài nộp

Có thể sử dụng Postman hoặc công cụ HTTP để gửi yêu cầu.

**Request:**

```http
POST http://localhost:5200/api/assignments/1/submissions
Content-Type: application/json
```

**Body:**

```json
{
  "studentCode": "DTC245200054",
  "repositoryUrl": "https://github.com/your-username/your-assignment"
}
```

API tiếp nhận bài nộp và trả về mã `submissionId` cùng trạng thái ban đầu `received`. Dùng mã này để kiểm tra kết quả:

```http
GET http://localhost:5200/api/submissions/{submissionId}
```

### Luồng xử lý

1. Submission API kiểm tra bài tập và thông tin sinh viên.
2. Submission API tạo bài nộp với trạng thái `received`.
3. Yêu cầu chấm bài được gửi vào RabbitMQ.
4. Grading Worker nhận công việc và cập nhật trạng thái `processing`.
5. Worker mô phỏng chấm bài, sau đó cập nhật trạng thái `graded` hoặc `failed`.
6. Worker phát sự kiện `SubmissionGraded` để Notification API xử lý thông báo.

## 9. Các trạng thái bài nộp

| Trạng thái | Ý nghĩa |
|---|---|
| `received` | Hệ thống đã tiếp nhận bài nộp |
| `processing` | Worker đang xử lý/chấm bài |
| `graded` | Đã chấm xong |
| `failed` | Xử lý hoặc gửi yêu cầu chấm bài thất bại |

## 10. Dịch vụ gRPC

File Protocol Buffers:

`src/Grading.GrpcService/Protos/grading.proto`

Dịch vụ định nghĩa:

- Service: `GradingService`
- Method: `GradeSubmission`
- Request: `GradeSubmissionRequest`
- Response: `GradeSubmissionReply`

Cổng chạy độc lập: `localhost:5101` (HTTP/2).

## 11. Kiểm thử cơ bản

1. Build solution và bảo đảm không có lỗi biên dịch.
2. Khởi động Docker Compose.
3. Truy cập RabbitMQ Management UI.
4. Gọi `GET /api/assignments` để xem danh sách bài tập.
5. Gửi bài nộp bằng endpoint POST.
6. Lưu `submissionId` từ phản hồi.
7. Gọi GET trạng thái bài nộp để theo dõi `received` → `processing` → `graded`.
8. Kiểm tra Notification API sau khi Worker phát sự kiện.

## 12. Hướng phát triển

- Tích hợp bộ chấm mã nguồn thực tế thay cho điểm mô phỏng.
- Lưu bài tập, bài nộp và kết quả vào cơ sở dữ liệu.
- Bổ sung xác thực và phân quyền sinh viên/giảng viên.
- Bổ sung retry, dead-letter queue và cơ chế chống xử lý trùng message.
- Hoàn thiện giao diện theo dõi bài nộp và thông báo.
- Bổ sung kiểm thử tự động và CI/CD.

## 13. Tác giả

**Trần Phương Nam**  
Mã sinh viên: **DTC245200054**

Repository: https://github.com/dtc245200054-debug/EduSubmit

---

*Dự án học tập về xây dựng hệ thống phân tán với ASP.NET Core, RabbitMQ, gRPC, SignalR và Docker.*
