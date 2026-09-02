using QuotaOrb.Core.Providers.Codex;

namespace QuotaOrb.Core.Tests.Providers.Codex;

public sealed class ProcessCodexRpcTransportTests
{
    [Fact]
    public async Task Start_UsesSupportedReadOnlyApprovalPolicy()
    {
        var shell = Environment.GetEnvironmentVariable("ComSpec")
            ?? throw new InvalidOperationException("Windows command processor was not found.");
        await using var transport = ProcessCodexRpcTransport.Start(
            new CodexCommand(shell, new[] { "/d", "/s", "/c", "echo" }));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var arguments = await transport.ReadLineAsync(timeout.Token);

        Assert.Equal("-s read-only -a never app-server", arguments);
    }
}
