
namespace EduSubmit.Contracts;

public static class MessagingNames
{
    // Queue nhan cong viec cham bai.
    public const string GradingQueue =
        "edusubmit.grading.jobs";

    // Topic Exchange phat su kien bai nop.
    public const string SubmissionEventsExchange =
        "edusubmit.submission.events";

    // Routing key cua su kien cham bai xong.
    public const string SubmissionGradedRoutingKey =
        "submission.graded";

    // Queue rieng cua Notification.Api.
    public const string NotificationQueue =
        "edusubmit.notification.submission-graded";
}
