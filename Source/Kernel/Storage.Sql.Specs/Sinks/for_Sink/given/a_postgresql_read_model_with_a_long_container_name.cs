// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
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

    protected ReplayContext FirstReplay => ReplayContext() with { ContainerName = Container, RevertContainerName = FirstBackup };

    protected ReadModelDefinition OtherReadModel => CreateReadModelDefinition() with { Identifier = "other-model", ContainerName = OtherLiveTable };

    string OtherLiveTable => PrimaryKeyNames.TableIdentifier(DatabaseType.PostgreSql, FirstBackup);

    protected override PostgreSqlSinkHarness CreateSqlHarness() => new() { Fixture = fixture };

    protected override ReadModelDefinition CreateReadModelDefinition() => base.CreateReadModelDefinition() with { ContainerName = Container };

    protected void RegisterReadModels(params ReadModelDefinition[] registered) =>
        _sqlHarness.RegisteredReadModels = () => Task.FromResult<IEnumerable<ReadModelDefinition>>(registered);

    protected async Task WriteToOtherLiveTable(bool register)
    {
        var other = OtherReadModel;
        var sink = _sqlHarness.CreateSink(other);
        await sink.ApplyChanges(_key, ChangesetSettingCountTo(7), 41UL, SinkWriteMode.ExactlyOnce);
        if (register)
        {
            RegisterReadModels(CreateReadModelDefinition(), other);
            _sink = _sqlHarness.CreateSink(CreateReadModelDefinition());
        }
    }

    protected async Task<int?> OtherLiveCount() => await TableExists(OtherLiveTable) ? await StoredCount(OtherLiveTable) : null;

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

    protected async Task<bool> ClaimedInEarlierRelease(string revertName)
    {
        await using var context = OpenInspectionContext();
        var physicalName = PrimaryKeyNames.TableIdentifier(DatabaseType.PostgreSql, revertName);
        return await context.ReplayPromotions
            .AnyAsync(promotion => promotion.BackupTableName == physicalName && promotion.RevertContainerName != revertName);
    }

    protected async Task<int> TableClaimCount()
    {
        await using var context = OpenInspectionContext();
        return await context.ReplayPromotions.CountAsync(promotion => promotion.RevertContainerName == ReplayPromotion.TableClaimPrefix);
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
