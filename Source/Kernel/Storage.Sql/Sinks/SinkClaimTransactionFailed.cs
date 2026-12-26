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
    internal SinkClaimTransactionFailed(Exception failure)
        : this(ProviderCode(failure), new SqlStorageErrorClassifier().IsTransient(failure))
    {
    }

    SinkClaimTransactionFailed((string? State, int? Number) code, bool isTransient)
        : base(code switch
        {
            ({ } state, _) => $"The read model claim transaction failed (SQLSTATE {state}).",
            (_, { } number) => string.Create(CultureInfo.InvariantCulture, $"The read model claim transaction failed (error {number})."),
            _ => "The read model claim transaction failed."
        })
    {
        SqlState = code.State;
        Number = code.Number;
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

    static (string? State, int? Number) ProviderCode(Exception failure) => failure switch
    {
        PostgresException postgres => (postgres.SqlState, null),
        SqlException sql => (null, sql.Number),
        SqliteException sqlite => (null, sqlite.SqliteErrorCode),
        { InnerException: { } inner } => ProviderCode(inner),
        _ => (null, null)
    };
}
