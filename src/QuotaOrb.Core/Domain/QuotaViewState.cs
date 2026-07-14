namespace QuotaOrb.Core.Domain;

public sealed record QuotaViewState(
    int? DisplayPercent,
    QuotaRisk Risk,
    QuotaWindow? Current,
    QuotaWindow? Weekly,
    DateTimeOffset UpdatedAt,
    QuotaReadError? Error)
{
    public static QuotaViewState Loading(DateTimeOffset now) =>
        new(null, QuotaRisk.Loading, null, null, now, null);
}
