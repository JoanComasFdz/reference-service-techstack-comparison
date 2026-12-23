namespace PerformanceTester.Infrastructure.Messaging;

/// <summary>
/// Opening a channel on a connection that was just opened, without leaving a half-open connection behind.
/// </summary>
public static class ChannelOpening
{
    /// <summary>
    /// Runs <paramref name="open"/> on <paramref name="connection"/>. If that fails or is cancelled, disposes the
    /// connection (which closes it, and any channel on it) before the error propagates.
    /// </summary>
    /// <typeparam name="TConnection">The connection.</typeparam>
    /// <typeparam name="TChannel">What <paramref name="open"/> opens on it.</typeparam>
    /// <param name="connection">The connection, owned by the caller until <paramref name="open"/> succeeds.</param>
    /// <param name="open">Opens the channel and sets it up.</param>
    /// <param name="cancellationToken">Cancels <paramref name="open"/>.</param>
    /// <returns>What <paramref name="open"/> returned.</returns>
    public static async Task<TChannel> OpenOrCloseAsync<TConnection, TChannel>(
        TConnection connection,
        Func<TConnection, CancellationToken, Task<TChannel>> open,
        CancellationToken cancellationToken)
        where TConnection : IAsyncDisposable
    {
        var opening = open(connection, cancellationToken);
        await ((Task)opening).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!opening.IsCompletedSuccessfully)
        {
            await connection.DisposeAsync();
        }

        return await opening;
    }
}
