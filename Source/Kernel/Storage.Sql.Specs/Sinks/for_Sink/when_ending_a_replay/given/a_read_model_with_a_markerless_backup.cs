// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay.given;

public abstract class a_read_model_with_a_markerless_backup<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    protected ReplayContext _oldReplay;
    protected ReplayContext _newReplay;
    protected Exception? _error;
    protected int? _primary;
    protected int _removedMarkers;
    protected int _remainingMarkers;
    protected bool _oldBackupExists;

    async Task Establish()
    {
        var name = CreateReadModelDefinition().ContainerName.Value;
        _oldReplay = ReplayContext() with { ContainerName = name, RevertContainerName = $"{name}-20260607110000" };
        _newReplay = ReplayContext() with { ContainerName = name, RevertContainerName = $"{name}-20260607120000-22222222" };
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
        await _sink.BeginReplay(_oldReplay);
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(2), 42UL);
        await _sink.EndReplay(_oldReplay);

        // Leave the same tables and primary-key names as a pre-marker deployment.
        await using var context = OpenInspectionContext();
        var madeName = await context.ReplayPromotions.Select(promotion => promotion.BackupTableName).SingleAsync();
        _removedMarkers = await context.ReplayPromotions.ExecuteDeleteAsync();

        // Such a deployment left a long backup name truncated by the database.
        var earlierName = PrimaryKeyNames.TableIdentifier(context.Database.GetDatabaseType(), _oldReplay.RevertContainerName.Value);
        if (madeName != earlierName)
        {
            var helper = context.GetService<ISqlGenerationHelper>();
#pragma warning disable EF1002 // Specification-owned identifiers delimited by the provider.
            await context.Database.ExecuteSqlRawAsync($"ALTER TABLE {helper.DelimitIdentifier(madeName!)} RENAME TO {helper.DelimitIdentifier(earlierName)}");
#pragma warning restore EF1002
        }
    }

    protected async Task PromoteNewReplay()
    {
        await RebuildNewReplay();
        await EndNewReplay();
    }

    protected async Task RebuildNewReplay()
    {
        await _sink.BeginReplay(_newReplay);
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(3), 43UL);
    }

    protected async Task EndNewReplay()
    {
        _error = await Catch.Exception(() => _sink.EndReplay(_newReplay));
        _primary = await CurrentCountOrNull();
    }

    protected async Task PromoteAndPrune()
    {
        await PromoteNewReplay();
        await _sink.Remove(_oldReplay.RevertContainerName);
        _oldBackupExists = await TableExists(_oldReplay.RevertContainerName.Value);
        await using var context = OpenInspectionContext();
        _remainingMarkers = await context.ReplayPromotions.CountAsync();
    }
}
