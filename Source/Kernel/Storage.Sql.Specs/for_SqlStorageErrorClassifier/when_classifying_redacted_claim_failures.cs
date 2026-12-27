// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.for_SqlStorageErrorClassifier;

/// <summary>
/// Claim failures keep retry classification and provider codes without exposing row keys.
/// </summary>
public class when_classifying_redacted_claim_failures : Specification
{
    const string RowKey = "sensitive-row-key";
    readonly SqlStorageErrorClassifier _classifier = new();
    SinkClaimTransactionFailed _transient;
    SinkClaimTransactionFailed _permanent;
    SinkClaimTransactionFailed _sqlServer;
    SinkClaimTransactionFailed _timedOut;
    SinkClaimTransactionFailed _sqlServerTimedOut;
    SinkClaimTransactionFailed _sqlServerWaitTimedOut;
    SinkClaimTransactionFailed _sqlServerTimedOutLater;
    bool _originalTransient;
    bool _originalPermanent;

    void Because()
    {
        var transient = new DbUpdateException($"Updating {RowKey}", new SqliteException($"Busy writing {RowKey}", 5, 517));
        var permanent = new DbUpdateException($"Updating {RowKey}", new PostgresException($"Duplicate key {RowKey}", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: $"PK_{RowKey}"));
        _originalTransient = _classifier.IsTransient(transient);
        _originalPermanent = _classifier.IsTransient(permanent);
        _transient = new SinkClaimTransactionFailed(transient);
        _permanent = new SinkClaimTransactionFailed(permanent);
        _sqlServer = new SinkClaimTransactionFailed(new DbUpdateException($"Updating {RowKey}", a_sql_server_error.WithNumbers(2627)));
        _timedOut = new SinkClaimTransactionFailed(new DbUpdateException($"Updating {RowKey}", new NpgsqlException($"Reading {RowKey}", new TimeoutException($"Waiting for {RowKey}"))));
        _sqlServerTimedOut = new SinkClaimTransactionFailed(new DbUpdateException($"Updating {RowKey}", a_sql_server_error.WithNumbers(-2)));
        _sqlServerWaitTimedOut = new SinkClaimTransactionFailed(new DbUpdateException($"Updating {RowKey}", a_sql_server_error.WithNumbers(258)));
        _sqlServerTimedOutLater = new SinkClaimTransactionFailed(new DbUpdateException($"Updating {RowKey}", a_sql_server_error.WithNumbers(3621, -2)));
    }

    /// <summary>Retains a SQLite busy failure's retry classification.</summary>
    [Fact]
    public void should_preserve_the_transient_classification() =>
        (_originalTransient && _classifier.IsTransient(_transient)).ShouldBeTrue();

    /// <summary>Retains a unique violation's non-retryable classification.</summary>
    [Fact]
    public void should_preserve_the_non_transient_classification() =>
        (_originalPermanent || _classifier.IsTransient(_permanent)).ShouldBeFalse();

    /// <summary>Retains the numeric SQLite error code.</summary>
    [Fact]
    public void should_keep_the_error_number() => _transient.Number.ShouldEqual(5);

    /// <summary>Retains the PostgreSQL SQLSTATE.</summary>
    [Fact]
    public void should_keep_the_sqlstate() => _permanent.SqlState.ShouldEqual(PostgresErrorCodes.UniqueViolation);

    /// <summary>Retains the SQL Server error number.</summary>
    [Fact]
    public void should_keep_the_sql_server_error_number() => _sqlServer.Number.ShouldEqual(2627);

    /// <summary>Retains what identifies a SQLite failure.</summary>
    [Fact]
    public void should_describe_the_sqlite_failure() => _transient.Message.ShouldContain("SqliteException, error 5, extended error 517");

    /// <summary>Retains what identifies a PostgreSQL failure.</summary>
    [Fact]
    public void should_describe_the_postgresql_failure() => _permanent.Message.ShouldContain("PostgresException, SQLSTATE 23505");

    /// <summary>Retains the timeout that tells an unanswered write from one that was refused.</summary>
    [Fact]
    public void should_keep_the_timeout() => _timedOut.InnerException.ShouldBeOfExactType<TimeoutException>();

    /// <summary>Recognizes a SQL Server command timeout, which the driver reports by number only.</summary>
    [Fact]
    public void should_report_a_sql_server_command_timeout_as_a_timeout() => _sqlServerTimedOut.InnerException.ShouldBeOfExactType<TimeoutException>();

    /// <summary>Recognizes a SQL Server connection wait timeout, which the driver reports by number only.</summary>
    [Fact]
    public void should_report_a_sql_server_wait_timeout_as_a_timeout() => _sqlServerWaitTimedOut.InnerException.ShouldBeOfExactType<TimeoutException>();

    /// <summary>Recognizes a SQL Server timeout that follows another error in the same failure.</summary>
    [Fact]
    public void should_report_a_timeout_that_is_not_the_first_sql_server_error() => _sqlServerTimedOutLater.InnerException.ShouldBeOfExactType<TimeoutException>();

    /// <summary>Does not report a timeout for a write the database refused.</summary>
    [Fact]
    public void should_not_report_a_refused_write_as_a_timeout() => _permanent.InnerException.ShouldBeNull();

    /// <summary>Does not retain any row key, including through an inner exception.</summary>
    [Fact]
    public void should_not_expose_row_keys() =>
        new[] { _transient, _permanent, _sqlServer, _timedOut, _sqlServerTimedOut, _sqlServerWaitTimedOut, _sqlServerTimedOutLater }.ShouldEachConformTo(failure => !failure.ToString().Contains(RowKey, StringComparison.Ordinal));
}
