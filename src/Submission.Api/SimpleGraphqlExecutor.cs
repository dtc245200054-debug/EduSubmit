
using System.Text.RegularExpressions;

sealed class SimpleGraphqlExecutor
{
    private static readonly string[] SupportedAssignmentFields =
    [
        "id",
        "title",
        "description",
        "dueDate",
        "isOpen",
        "submissionCount"
    ];

    private readonly IReadOnlyList<AssignmentDto> assignments;
    private readonly IReadOnlyList<SubmissionDto> submissions;
    private readonly object submissionsLock;

    public SimpleGraphqlExecutor(
        IReadOnlyList<AssignmentDto> assignments,
        IReadOnlyList<SubmissionDto> submissions,
        object submissionsLock)
    {
        this.assignments = assignments;
        this.submissions = submissions;
        this.submissionsLock = submissionsLock;
    }

    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlResponse.FromError(
                "Truy van GraphQL khong duoc rong.");
        }

        var requestedFields = ParseAssignmentFields(query);

        if (requestedFields.Count == 0)
        {
            return GraphqlResponse.FromError(
                "Truy van can co dang: query { assignments { id title } }.");
        }

        var unsupportedFields = requestedFields
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();

        if (unsupportedFields.Length > 0)
        {
            return GraphqlResponse.FromError(
                $"Truong khong ho tro: {string.Join(", ", unsupportedFields)}.");
        }

        lock (submissionsLock)
        {
            var result = assignments
                .Select(assignment => ShapeAssignment(assignment, requestedFields))
                .ToArray();

            return GraphqlResponse.FromData(
                new Dictionary<string, object?>
                {
                    ["assignments"] = result
                });
        }
    }

    private static IReadOnlyList<string> ParseAssignmentFields(string query)
    {
        var normalized = Regex.Replace(query, @"\s+", " ");

        var match = Regex.Match(
            normalized,
            @"assignments\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
            RegexOptions.IgnoreCase);

        if (!match.Success)
        {
            return [];
        }

        return match.Groups["fields"].Value
            .Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private Dictionary<string, object?> ShapeAssignment(
        AssignmentDto assignment,
        IReadOnlyList<string> requestedFields)
    {
        var shaped = new Dictionary<string, object?>();

        foreach (var field in requestedFields)
        {
            shaped[field] = field switch
            {
                "id" => assignment.Id,
                "title" => assignment.Title,
                "description" => assignment.Description,
                "dueDate" => assignment.DueDate.ToString("yyyy-MM-dd"),
                "isOpen" => assignment.IsOpen,
                "submissionCount" => submissions.Count(
                    submission => submission.AssignmentId == assignment.Id),
                _ => null
            };
        }

        return shaped;
    }
}

sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    string[]? Errors)
{
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(
        Dictionary<string, object?> data)
    {
        return new GraphqlResponse(data, null);
    }

    public static GraphqlResponse FromError(string message)
    {
        return new GraphqlResponse(null, [message]);
    }
}

sealed record GraphqlRequest(string Query);
