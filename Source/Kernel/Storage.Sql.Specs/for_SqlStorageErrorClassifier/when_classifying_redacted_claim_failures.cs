// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
    bool _originalTransient;
    bool _originalPermanent;

    void Because()
    {
        var transient = new DbUpdateException($"Updating {RowKey}", new SqliteException($"Busy writing {RowKey}", 5));
        var permanent = new DbUpdateException($"Updating {RowKey}", new PostgresException($"Duplicate key {RowKey}", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation));
        _originalTransient = _classifier.IsTransient(transient);
        _originalPermanent = _classifier.IsTransient(permanent);
        _transient = new SinkClaimTransactionFailed(transient);
        _permanent = new SinkClaimTransactionFailed(permanent);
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

    /// <summary>Does not retain either exception's row key or its provider exception.</summary>
    [Fact]
    public void should_not_expose_row_keys() =>
        new[] { _transient, _permanent }.ShouldEachConformTo(failure =>
            !failure.Message.Contains(RowKey, StringComparison.Ordinal) && failure.InnerException is null);
}
