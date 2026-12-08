
using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public class GradingServiceImpl
    : GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        int score;
        string feedback;

        // Mô phỏng quy tắc chấm bài
        if (string.IsNullOrWhiteSpace(request.AnswerText))
        {
            score = 0;
            feedback = "Bai nop khong co noi dung de cham.";
        }
        else if (request.AnswerText.StartsWith(
            "https://",
            StringComparison.OrdinalIgnoreCase))
        {
            score = 85;
            feedback = "Da nhan duoc lien ket bai nop. Bai nop dat yeu cau co ban.";
        }
        else
        {
            score = 60;
            feedback = "Da nhan bai nop nhung can kiem tra lai noi dung.";
        }

        // Trả kết quả về cho gRPC Client
        var reply = new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "EduSubmit Grading Service"
        };

        return Task.FromResult(reply);
    }
}
