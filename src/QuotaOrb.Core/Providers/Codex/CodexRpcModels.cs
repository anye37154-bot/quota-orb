namespace QuotaOrb.Core.Providers.Codex;

public sealed record RpcRateLimitsResponse(RpcRateLimits RateLimits);

public sealed record RpcRateLimits(
    RpcRateLimitWindow? Primary,
    RpcRateLimitWindow? Secondary);

public sealed record RpcRateLimitWindow(
    double UsedPercent,
    int? WindowDurationMins,
    long? ResetsAt);

public sealed class CodexRpcException : Exception
{
    public CodexRpcException(int code, string message)
        : base(message)
    {
        Code = code;
    }

    public int Code { get; }
}
