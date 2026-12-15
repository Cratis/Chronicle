// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>Writes append rows with PostgreSQL binary COPY using the event sequence's EF table and column mappings.</summary>
internal sealed class PostgreSqlEventCopy
{
    static readonly ConditionalWeakTable<IModel, PostgreSqlEventCopy> _writers = new();

    readonly string _command;
    readonly Column[] _columns;

    PostgreSqlEventCopy(EventSequenceDbContext context)
    {
        var entity = context.Model.FindEntityType(typeof(EventEntry))!;
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var sql = context.GetService<ISqlGenerationHelper>();
        using var command = new NpgsqlCommand();

        // A complex or shadow property would be silently skipped or fail here; refuse to build rather than drop a column.
        if (entity.GetComplexProperties().Any() || entity.GetProperties().Any(property => property.IsShadowProperty()))
        {
            throw new NotSupportedException($"The event entry has complex or shadow properties that the PostgreSQL COPY writer does not map; add support before introducing them.");
        }

        // Include every insertable column. Like EF, leave append-ignored history columns to the database.
        _columns = entity.GetProperties()
            .Where(property => property.GetBeforeSaveBehavior() == PropertySaveBehavior.Save)
            .Select(property => MapColumn(property, table, command)).ToArray();
        var columnList = string.Join(", ", _columns.Select(column => sql.DelimitIdentifier(column.Name)));
        _command = $"COPY {sql.DelimitIdentifier(table.Name, table.Schema)} ({columnList}) FROM STDIN (FORMAT BINARY)";
    }

    /// <summary>Copies the events and saves pending EF entries (such as named tags) in the same transaction.</summary>
    /// <param name="context">The owning PostgreSQL context, with pending named tags.</param>
    /// <param name="entries">The prepared events to append.</param>
    /// <param name="onWriteIssued">Called immediately before dispatch, after opening the transaction.</param>
    /// <param name="cancellationToken">Cancels the batch before commit.</param>
    /// <returns>The completion of the batch write.</returns>
    public static async Task WriteBatch(EventSequenceDbContext context, IReadOnlyList<EventEntry> entries, Action onWriteIssued, CancellationToken cancellationToken)
    {
        var writer = _writers.GetValue(context.Model, _ => new PostgreSqlEventCopy(context));
        var failure = await context.Database.CreateExecutionStrategy().ExecuteAsync(WriteOnce, cancellationToken);
        failure?.Throw();

        async Task<ExceptionDispatchInfo?> WriteOnce(CancellationToken token)
        {
            var writing = false;
            try
            {
                await using var transaction = await context.Database.BeginTransactionAsync(token);
                writing = true;
                onWriteIssued();

                // The importer participates in the transaction already active on this EF-owned connection.
                await writer.Import((NpgsqlConnection)context.Database.GetDbConnection(), entries, token);
                if (context.ChangeTracker.HasChanges())
                {
                    await context.SaveChangesAsync(token);
                }
                token.ThrowIfCancellationRequested();

                // Do not turn cancellation after commit dispatch into a reported rollback.
                await transaction.CommitAsync(CancellationToken.None);
                return null;
            }
            catch (Exception error) when (writing)
            {
                // Opening the transaction can retry (e.g. after credential refresh), but never replay an issued write.
                return ExceptionDispatchInfo.Capture(error);
            }
        }
    }

    static Column MapColumn(IProperty property, StoreObjectIdentifier table, NpgsqlCommand command)
    {
        var mapping = property.GetRelationalTypeMapping();
        var parameter = (NpgsqlParameter)mapping.CreateParameter(command, string.Empty, null);
        return new(property.GetColumnName(table)!, property.GetGetter(), mapping, parameter.NpgsqlDbType);
    }

    async Task Import(NpgsqlConnection connection, IReadOnlyList<EventEntry> entries, CancellationToken cancellationToken)
    {
        try
        {
            await using var copy = await connection.BeginBinaryImportAsync(_command, cancellationToken);
            foreach (var entry in entries)
            {
                await copy.StartRowAsync(cancellationToken);
                foreach (var column in _columns)
                {
                    await copy.WriteAsync(column.ProviderValue(entry), column.Type, cancellationToken);
                }
            }
            await copy.CompleteAsync(cancellationToken);
        }
        catch (PostgresException error)
        {
            // COPY surfaces 23505 and other server rejections directly. Match EF's shape so the same
            // sequence/publication classifiers and unrelated-constraint behavior apply to both paths.
            throw new DbUpdateException(RelationalStrings.UpdateStoreException, error);
        }
    }

    sealed record Column(string Name, IClrPropertyGetter Getter, RelationalTypeMapping Mapping, NpgsqlDbType Type)
    {
        public object? ProviderValue(EventEntry entry)
        {
            var value = Getter.GetClrValue(entry);
            return Mapping.Converter is { } converter ? converter.ConvertToProvider(value) : value;
        }
    }
}
