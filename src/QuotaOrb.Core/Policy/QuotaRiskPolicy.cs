using QuotaOrb.Core.Domain;

namespace QuotaOrb.Core.Policy;

public static class QuotaRiskPolicy
{
    public static QuotaViewState Evaluate(
        QuotaSnapshot? snapshot,
        QuotaReadError? error,
        DateTimeOffset now)
    {
        if (error is not null)
        {
            return new QuotaViewState(
                null,
                QuotaRisk.Error,
                snapshot?.Current,
                snapshot?.Weekly,
                now,
                error);
        }

        if (snapshot is null)
        {
            return QuotaViewState.Loading(now);
        }

        var valid = new[] { snapshot.Current, snapshot.Weekly }
            .Where(window => window is not null)
            .Cast<QuotaWindow>()
            .Select(window => window.RemainingPercent)
            .ToArray();

        if (valid.Length == 0)
        {
            return new QuotaViewState(
                null,
                QuotaRisk.Error,
                null,
                null,
                now,
                new QuotaReadError("no-limits", "Codex returned no rate-limit windows."));
        }

        var display = (int)Math.Round(valid.Min(), MidpointRounding.AwayFromZero);
        var risk = display > 40
            ? QuotaRisk.Safe
            : display >= 20
                ? QuotaRisk.Warning
                : QuotaRisk.Critical;

        return new QuotaViewState(
            display,
            risk,
            snapshot.Current,
            snapshot.Weekly,
            snapshot.FetchedAt,
            null);
    }
}
