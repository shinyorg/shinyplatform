using Microsoft.Data.Sqlite;

namespace Shiny.Sqlite.MauiDevFlow;

/// <summary>
/// One tool call's connection. Opened per call and closed after it, unpooled, so the plugin never holds a
/// lock, a read transaction or the file open between calls, and never sees a stale file the app replaced.
/// </summary>
sealed class SqliteSession : IDisposable
{
    readonly CancellationTokenSource deadline;
    readonly CancellationTokenRegistration interrupt;

    public SqliteSession(DatabaseTarget database, bool write, SqliteDevFlowOptions options, CancellationToken cancellationToken)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = database.FullPath,
            // ReadWrite, not ReadWriteCreate: a mistyped path must not leave an empty database behind.
            Mode = write ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
            Pooling = false,
            // Microsoft.Data.Sqlite retries a busy or locked statement until this runs out.
            DefaultTimeout = Math.Max(1, (int)Math.Ceiling(options.BusyTimeout.TotalSeconds))
        };
        if (database.Password is { Length: > 0 } password)
            builder.Password = password;

        deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(options.QueryTimeout);
        Connection = new SqliteConnection(builder.ToString());
        try
        {
            Connection.Open();
            options.ConfigureConnection?.Invoke(Connection);
            // A runaway statement is stopped where it is, not when it next returns a row.
            interrupt = deadline.Token.Register(static state => SQLitePCL.raw.sqlite3_interrupt(((SqliteConnection)state!).Handle), Connection);
        }
        catch
        {
            Connection.Dispose();
            deadline.Dispose();
            throw;
        }
    }

    public SqliteConnection Connection { get; }

    /// <summary>Cancelled when the caller disconnects or the call runs past the query timeout.</summary>
    public CancellationToken Token => deadline.Token;

    public SqliteCommand Command(string sql, SqliteTransaction? transaction = null)
    {
        var command = Connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        return command;
    }

    public T Scalar<T>(string sql, SqliteTransaction? transaction = null)
    {
        using var command = Command(sql, transaction);
        return (T)Convert.ChangeType(command.ExecuteScalar()!, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        // Unregistering first waits out a running interrupt, so it never touches a closed handle.
        interrupt.Dispose();
        Connection.Dispose();
        deadline.Dispose();
    }
}
