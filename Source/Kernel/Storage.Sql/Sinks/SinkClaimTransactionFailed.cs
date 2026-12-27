// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Exposes a claim transaction failure without exposing provider messages that can contain row keys.
/// </summary>
internal sealed class SinkClaimTransactionFailed : DbException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SinkClaimTransactionFailed"/> class.
    /// </summary>
    /// <param name="failure">The original failure, used only to capture safe diagnostics.</param>
    /// <remarks>
    /// A timeout stays visible as a new inner <see cref="TimeoutException"/>, because the kind of failure decides whether
    /// the observer is retried or treated as unable to handle the event.
    /// </remarks>
    internal SinkClaimTransactionFailed(Exception failure)
        : this(Describe(failure), new SqlStorageErrorClassifier().IsTransient(failure), HasTimeout(failure))
    {
    }

    SinkClaimTransactionFailed(ProviderFailure provider, bool isTransient, bool timedOut)
        : base(
            $"The read model claim transaction failed ({provider.Description}).",
            timedOut ? new TimeoutException("The read model claim transaction timed out.") : null)
    {
        SqlState = provider.State;
        Number = provider.Number;
        IsTransient = isTransient;
    }

    /// <inheritdoc/>
    public override string? SqlState { get; }

    /// <inheritdoc/>
    public override bool IsTransient { get; }

    /// <summary>
    /// Gets the provider error number, when the provider uses numeric codes.
    /// </summary>
    internal int? Number { get; }

    static ProviderFailure Describe(Exception failure)
    {
        for (var current = failure; current is not null; current = current.InnerException)
        {
            var type = current.GetType().Name;
            switch (current)
            {
                case PostgresException postgres:
                    // The constraint name is left out: a trigger can raise an error with any text in that field.
                    return new($"{type}, SQLSTATE {postgres.SqlState}", postgres.SqlState, null);

                case SqlException sql:
                    return new(string.Create(CultureInfo.InvariantCulture, $"{type}, error {sql.Number}"), null, sql.Number);

                case SqliteException sqlite:
                    return new(string.Create(CultureInfo.InvariantCulture, $"{type}, error {sqlite.SqliteErrorCode}, extended error {sqlite.SqliteExtendedErrorCode}"), null, sqlite.SqliteErrorCode);
            }
        }

        return new(failure.GetType().Name, null, null);
    }

    static bool HasTimeout(Exception? failure) => failure switch
    {
        null => false,
        TimeoutException => true,

        // SqlClient reports a command timeout (-2) and a connection wait timeout (258) by number only.
        // One failure can carry several errors, and the timeout does not have to be the first.
        SqlException sql when sql.Errors.Cast<SqlError>().Any(error => error.Number is -2 or 258) => true,
        AggregateException aggregate => aggregate.InnerExceptions.Any(HasTimeout),
        _ => HasTimeout(failure.InnerException)
    };

    readonly record struct ProviderFailure(string Description, string? State, int? Number);
}
