namespace Data.DTO;

public sealed record BulkStatusChangeResult(
    int SuccessCount,
    int FailureCount,
    IReadOnlyList<string> Errors);
