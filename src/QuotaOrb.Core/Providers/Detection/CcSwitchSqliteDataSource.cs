using Microsoft.Data.Sqlite;

namespace QuotaOrb.Core.Providers.Detection;

public sealed class CcSwitchSqliteDataSource : ICcSwitchDataSource
{
    private const string CurrentProviderByIdQuery = """
        SELECT p.id, p.name, p.settings_config, p.meta,
               pc.listen_address, pc.listen_port
        FROM providers AS p
        JOIN proxy_config AS pc ON pc.app_type = p.app_type
        WHERE p.app_type = 'codex' AND p.is_current = 1 AND p.id = $provider_id
        LIMIT 1
        """;

    private readonly string _databasePath;

    static CcSwitchSqliteDataSource()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
    }

    public CcSwitchSqliteDataSource(string? databasePath = null)
    {
        _databasePath = databasePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".cc-switch",
            "cc-switch.db");
    }

    public async ValueTask<CcSwitchSnapshot?> ReadCurrentCodexProviderAsync(
        CancellationToken cancellationToken = default)
    {
        var row = await ReadRowAsync(null, cancellationToken).ConfigureAwait(false);
        return row is null ? null : CcSwitchProviderParser.Parse(row);
    }

    public async ValueTask<string?> ReadCurrentCodexCredentialAsync(
        string providerId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerId))
        {
            return null;
        }

        var row = await ReadRowAsync(providerId, cancellationToken).ConfigureAwait(false);
        return row is null ? null : CcSwitchProviderParser.ReadCredential(row);
    }

    private async Task<CcSwitchDatabaseRow?> ReadRowAsync(
        string? providerId,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(_databasePath))
        {
            return null;
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 2
        }.ToString();

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = providerId is null
            ? CcSwitchProviderParser.CurrentCodexProviderQuery
            : CurrentProviderByIdQuery;
        if (providerId is not null)
        {
            command.Parameters.AddWithValue("$provider_id", providerId);
        }

        await using var reader = await command
            .ExecuteReaderAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return new CcSwitchDatabaseRow(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetInt32(5));
    }
}
