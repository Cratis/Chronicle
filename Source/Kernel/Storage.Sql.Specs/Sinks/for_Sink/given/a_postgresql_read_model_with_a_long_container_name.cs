// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.given;

/// <summary>
/// A read model on PostgreSQL whose container name is so long that the names derived from it exceed 63 bytes.
/// </summary>
/// <param name="fixture">The <see cref="PostgreSqlFixture"/> supplying the container.</param>
/// <remarks>
/// Backups are located through their completion markers, so the specifications do not depend on how a physical name is made.
/// </remarks>
public abstract class a_postgresql_read_model_with_a_long_container_name(PostgreSqlFixture fixture) : an_accumulating_sql_read_model<PostgreSqlSinkHarness>
{
    protected ulong _sequenceNumber;

    protected abstract int Length { get; }

    protected string Container => new('x', Length);

    protected string FirstBackup => $"{Container}-20260607110000-11111111";

    protected string SecondBackup => $"{Container}-20260607120000-22222222";

    protected override PostgreSqlSinkHarness CreateSqlHarness() => new() { Fixture = fixture };

    protected override ReadModelDefinition CreateReadModelDefinition() => base.CreateReadModelDefinition() with { ContainerName = Container };

    protected Task Write(int count) => _sink.ApplyChanges(_key, ChangesetSettingCountTo(count), ++_sequenceNumber);

    protected async Task Replay(int count, string backup)
    {
        var context = ReplayContext() with { ContainerName = Container, RevertContainerName = backup };
        await _sink.BeginReplay(context);
        await Write(count);
        await _sink.EndReplay(context);
    }

    protected async Task<int?> LiveCount()
    {
        var instance = await _sink.FindInPrimaryOrDefault(_key);
        return instance is null ? null : Convert.ToInt32(((IDictionary<string, object?>)instance)["count"], System.Globalization.CultureInfo.InvariantCulture);
    }

    protected async Task<string?> BackupTableOf(string backup)
    {
        await using var context = OpenInspectionContext();
        return await context.ReplayPromotions
            .Where(promotion => promotion.RevertContainerName == backup)
            .Select(promotion => promotion.BackupTableName)
            .SingleOrDefaultAsync();
    }

    protected async Task<int?> CountInBackup(string backup)
    {
        var table = await BackupTableOf(backup);
        return table is null ? null : await StoredCount(table);
    }
}
