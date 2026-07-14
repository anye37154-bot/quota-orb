using QuotaOrb.Core.Domain;
using QuotaOrb.Core.Policy;
using QuotaOrb.Core.Providers;

namespace QuotaOrb.Core.Refresh;

public sealed class QuotaStateService : IAsyncDisposable
{
    private readonly IQuotaProvider _provider;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _refreshInterval;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly object _lifecycleGate = new();
    private QuotaSnapshot? _lastSnapshot;
    private CancellationTokenSource? _loopCancellation;
    private Task? _loopTask;
    private bool _disposed;

    public QuotaStateService(
        IQuotaProvider provider,
        TimeProvider? timeProvider = null,
        TimeSpan? refreshInterval = null)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _refreshInterval = refreshInterval ?? TimeSpan.FromSeconds(15);

        if (_refreshInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(refreshInterval),
                "The refresh interval must be positive.");
        }

        Current = QuotaViewState.Loading(_timeProvider.GetUtcNow());
    }

    public QuotaViewState Current { get; private set; }

    public event EventHandler<QuotaViewState>? StateChanged;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        CancellationTokenSource loopCancellation;
        lock (_lifecycleGate)
        {
            if (_loopCancellation is not null)
            {
                return;
            }

            loopCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _loopCancellation = loopCancellation;
        }
        var loopToken = loopCancellation.Token;

        Publish(QuotaViewState.Loading(_timeProvider.GetUtcNow()));

        try
        {
            await RefreshNowAsync(loopToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            !cancellationToken.IsCancellationRequested &&
            loopToken.IsCancellationRequested)
        {
            return;
        }

        lock (_lifecycleGate)
        {
            if (!ReferenceEquals(_loopCancellation, loopCancellation) ||
                loopToken.IsCancellationRequested)
            {
                return;
            }

            _loopTask = RunPeriodicLoopAsync(loopToken);
        }
    }

    public async Task RefreshNowAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (!await _refreshGate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            var snapshot = await _provider.ReadAsync(cancellationToken).ConfigureAwait(false);
            _lastSnapshot = snapshot;
            Publish(QuotaRiskPolicy.Evaluate(snapshot, null, _timeProvider.GetUtcNow()));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (QuotaProviderException exception)
        {
            var error = new QuotaReadError(exception.Code, exception.Message);
            Publish(QuotaRiskPolicy.Evaluate(
                _lastSnapshot,
                error,
                _timeProvider.GetUtcNow()));
        }
        catch (Exception)
        {
            var error = new QuotaReadError(
                "unexpected",
                "Unexpected error while reading Codex quota.");
            Publish(QuotaRiskPolicy.Evaluate(
                _lastSnapshot,
                error,
                _timeProvider.GetUtcNow()));
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    public async Task StopAsync()
    {
        CancellationTokenSource? cancellation;
        Task? loop;

        lock (_lifecycleGate)
        {
            cancellation = _loopCancellation;
            loop = _loopTask;
            _loopCancellation = null;
            _loopTask = null;
        }

        if (cancellation is null)
        {
            return;
        }

        cancellation.Cancel();

        if (loop is not null)
        {
            try
            {
                await loop.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // Cancellation is the normal way to stop the periodic loop.
            }
        }

        cancellation.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await StopAsync().ConfigureAwait(false);
        _refreshGate.Dispose();
        _disposed = true;
    }

    private async Task RunPeriodicLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_refreshInterval, _timeProvider);

        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            await RefreshNowAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private void Publish(QuotaViewState state)
    {
        Current = state;
        StateChanged?.Invoke(this, state);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
