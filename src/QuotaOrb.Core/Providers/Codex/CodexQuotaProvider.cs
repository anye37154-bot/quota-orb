using System.ComponentModel;
using QuotaOrb.Core.Domain;

namespace QuotaOrb.Core.Providers.Codex;

public sealed class CodexQuotaProvider : IQuotaProvider
{
    private readonly Func<ICodexRpcTransport> _transportFactory;
    private readonly TimeProvider _timeProvider;

    public CodexQuotaProvider(
        Func<ICodexRpcTransport> transportFactory,
        TimeProvider? timeProvider = null)
    {
        _transportFactory = transportFactory ?? throw new ArgumentNullException(nameof(transportFactory));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public static CodexQuotaProvider CreateDefault()
    {
        return new CodexQuotaProvider(() =>
        {
            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var pathExt = Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD";
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var command = CodexCommandResolver.Resolve(path, pathExt, localAppData, programFiles);
            return ProcessCodexRpcTransport.Start(command);
        });
    }

    public async Task<QuotaSnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var transport = _transportFactory();
            await using var client = new CodexRpcClient(transport);
            await client.InitializeAsync(cancellationToken).ConfigureAwait(false);
            var response = await client.ReadRateLimitsAsync(cancellationToken).ConfigureAwait(false);

            var current = MapWindow(response.RateLimits.Primary);
            var weekly = MapWindow(response.RateLimits.Secondary);
            if (current is null && weekly is null)
            {
                throw new QuotaProviderException(
                    "no-limits",
                    "Codex returned no rate-limit windows.");
            }

            return new QuotaSnapshot(current, weekly, _timeProvider.GetUtcNow());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (QuotaProviderException)
        {
            throw;
        }
        catch (FileNotFoundException exception)
        {
            throw new QuotaProviderException(
                "cli-not-found",
                "Official Codex desktop runtime or CLI was not found.",
                exception);
        }
        catch (TimeoutException exception)
        {
            throw new QuotaProviderException(
                "timeout",
                "Codex rate-limit request timed out.",
                exception);
        }
        catch (CodexRpcException exception)
        {
            throw new QuotaProviderException(
                "rpc-error",
                exception.Message,
                exception);
        }
        catch (InvalidDataException exception)
        {
            throw new QuotaProviderException(
                "protocol-error",
                "Codex returned an invalid rate-limit response.",
                exception);
        }
        catch (EndOfStreamException exception)
        {
            throw new QuotaProviderException(
                "protocol-error",
                "Codex app-server closed before returning rate limits.",
                exception);
        }
        catch (Win32Exception exception)
        {
            throw new QuotaProviderException(
                "start-failed",
                "Official Codex CLI could not be started.",
                exception);
        }
        catch (InvalidOperationException exception)
        {
            throw new QuotaProviderException(
                "start-failed",
                "Official Codex CLI could not be started.",
                exception);
        }
    }

    private static QuotaWindow? MapWindow(RpcRateLimitWindow? window)
    {
        if (window is null)
        {
            return null;
        }

        TimeSpan? duration = window.WindowDurationMins is null
            ? null
            : TimeSpan.FromMinutes(Math.Max(0, window.WindowDurationMins.Value));
        DateTimeOffset? resetsAt = window.ResetsAt is null
            ? null
            : DateTimeOffset.FromUnixTimeSeconds(window.ResetsAt.Value);

        return new QuotaWindow(
            Math.Clamp(window.UsedPercent, 0d, 100d),
            duration,
            resetsAt);
    }
}
