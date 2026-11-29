
using System.Net;
using System.Net.Http.Json;

// 1. Dia chi API
var apiBaseUrl = args.Length > 0
    ? args[0]
    : "http://localhost:5000";

using var http = new HttpClient
{
    BaseAddress = new Uri(apiBaseUrl)
};

try
{
    // 2. Lay danh sach bai tap
    var assignmentsResponse = await http.GetAsync(
        "/api/assignments"
    );

    if (assignmentsResponse.StatusCode != HttpStatusCode.OK)
    {
        await PrintApiErrorAsync(assignmentsResponse);
        return;
    }

    var assignments = await assignmentsResponse.Content
        .ReadFromJsonAsync<List<AssignmentDto>>();

    Console.WriteLine("DANH SACH BAI TAP DANG MO:");

    foreach (var assignment in assignments ?? [])
    {
        Console.WriteLine(
            $"- {assignment.Id}: {assignment.Title}"
        );
    }

    if (assignments == null || assignments.Count == 0)
    {
        Console.WriteLine("Khong co bai tap.");
        return;
    }

    // 3. Chon bai tap dau tien
    var selectedAssignmentId = assignments[0].Id;

    // 4. Doc chi tiet bai tap
    var detailResponse = await http.GetAsync(
        $"/api/assignments/{selectedAssignmentId}"
    );

    if (detailResponse.StatusCode != HttpStatusCode.OK)
    {
        await PrintApiErrorAsync(detailResponse);
        return;
    }

    var assignmentDetail = await detailResponse.Content
        .ReadFromJsonAsync<AssignmentDto>();

    Console.WriteLine("\nCHI TIET BAI TAP:");

    Console.WriteLine("Tieu de: " + assignmentDetail?.Title);
    Console.WriteLine("Mo ta: " + assignmentDetail?.Description);

    // 5. Tao yeu cau nop bai
    var createRequest = new CreateSubmissionRequest(
        StudentCode: "SV001",
        RepositoryUrl: "https://example.com/sv001/rest-api"
    );

    var createResponse = await http.PostAsJsonAsync(
        $"/api/assignments/{selectedAssignmentId}/submissions",
        createRequest
    );

    // 6. Kiem tra ma trang thai
    if (createResponse.StatusCode != HttpStatusCode.Created)
    {
        await PrintApiErrorAsync(createResponse);
        return;
    }

    // 7. Doc ket qua tao bai nop
    var createdSubmission = await createResponse.Content
        .ReadFromJsonAsync<SubmissionDto>();

    Console.WriteLine("\nKET QUA NOP BAI:");

    Console.WriteLine(
        $"Ma luot nop: {createdSubmission?.Id}"
    );

    Console.WriteLine(
        $"Trang thai ban dau: {createdSubmission?.Status}"
    );

    // 8. Doc lai luot nop vua tao
    var submissionResponse = await http.GetAsync(
        $"/api/submissions/{createdSubmission?.Id}"
    );

    if (submissionResponse.StatusCode != HttpStatusCode.OK)
    {
        await PrintApiErrorAsync(submissionResponse);
        return;
    }

    var detail = await submissionResponse.Content
        .ReadFromJsonAsync<SubmissionDto>();

    Console.WriteLine("\nDOC LAI LUOT NOP:");

    Console.WriteLine("Sinh vien: " + detail?.StudentCode);
    Console.WriteLine("Repository: " + detail?.RepositoryUrl);

    // 9. Gui yeu cau sai de kiem tra HTTP 400
    var invalidResponse = await http.PostAsJsonAsync(
        $"/api/assignments/{selectedAssignmentId}/submissions",
        new CreateSubmissionRequest(
            StudentCode: "",
            RepositoryUrl: ""
        )
    );

    Console.WriteLine("\nKIEM TRA DU LIEU SAI:");

    Console.WriteLine(
        $"HTTP {(int)invalidResponse.StatusCode} {invalidResponse.StatusCode}"
    );

    await PrintApiErrorAsync(invalidResponse);
}
catch (HttpRequestException)
{
    Console.WriteLine("Khong ket noi duoc Submission API.");
    Console.WriteLine("Hay kiem tra API da duoc khoi dong.");
}
catch (Exception ex)
{
    Console.WriteLine("Loi: " + ex.Message);
}

// Ham xu ly phan hoi loi
static async Task PrintApiErrorAsync(HttpResponseMessage response)
{
    if (response.IsSuccessStatusCode)
    {
        return;
    }

    var error = await response.Content
        .ReadFromJsonAsync<ApiError>();

    Console.WriteLine(
        $"{error?.Code}: {error?.Message}"
    );
}

// DTO bai tap
record AssignmentDto(
    int Id,
    string Title,
    string Description,
    bool IsOpen
);

// DTO yeu cau tao bai nop
record CreateSubmissionRequest(
    string StudentCode,
    string RepositoryUrl
);

// DTO ket qua bai nop
record SubmissionDto(
    Guid Id,
    int AssignmentId,
    string StudentCode,
    string RepositoryUrl,
    string Status,
    DateTimeOffset ReceivedAt
);

// DTO loi
record ApiError(
    string Code,
    string Message
);
