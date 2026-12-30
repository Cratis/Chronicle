// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Storage.Events.Constraints;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Constraints;

/// <summary>
/// Stores the constraint index rebuilds an event store owes, one row per obligation.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
public class ConstraintReindexObligationStorage(EventStoreName eventStore, IDatabase database) : IConstraintReindexObligationStorage
{
    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<ConstraintReindexObligation>> GetAll()
    {
        await using var scope = await database.EventStore(eventStore);
        var rows = await scope.DbContext.ConstraintReindexObligations.AsNoTracking().ToListAsync();
        return [.. rows.Select(ToObligation)];
    }

    /// <inheritdoc/>
    public async Task Save(ConstraintReindexObligation obligation)
    {
        await using var scope = await database.EventStore(eventStore);
        await scope.DbContext.ConstraintReindexObligations.Upsert(ToEntry(obligation));
    }

    /// <inheritdoc/>
    public async Task Remove(ConstraintReindexObligationId id)
    {
        var rowId = IdFor(id);
        await using var scope = await database.EventStore(eventStore);
        await scope.DbContext.ConstraintReindexObligations.Where(row => row.Id == rowId).ExecuteDeleteAsync();
    }

    static string IdFor(ConstraintReindexObligationId id) => id.Value.ToString();

    static ConstraintReindexObligationEntry ToEntry(ConstraintReindexObligation obligation) => new()
    {
        Id = IdFor(obligation.Id),
        Constraints = JsonSerializer.Serialize(obligation.Constraints.Select(_ => _.Value)),
        Previous = JsonSerializer.Serialize(obligation.Previous.Select(_ => _.ToSql(1))),
        Covered = JsonSerializer.Serialize(obligation.Covered.Select(_ => new Target(_.Namespace.Value, _.EventSequenceId.Value, _.Constraint.Value))),
        Created = obligation.Created
    };

    static ConstraintReindexObligation ToObligation(ConstraintReindexObligationEntry row) => new(
        Guid.Parse(row.Id),
        [.. JsonSerializer.Deserialize<string[]>(row.Constraints)!.Select(_ => new ConstraintName(_))],
        [.. JsonSerializer.Deserialize<ConstraintDefinition[]>(row.Previous)!.Select(_ => _.ToKernel())],
        [.. JsonSerializer.Deserialize<Target[]>(row.Covered)!.Select(_ => new ConstraintIndexTarget(_.Namespace, _.EventSequenceId, _.Constraint))],
        row.Created);

    sealed record Target(string Namespace, string EventSequenceId, string Constraint);
}
