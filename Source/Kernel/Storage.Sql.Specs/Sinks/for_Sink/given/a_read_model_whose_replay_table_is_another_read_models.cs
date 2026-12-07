// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.given;

public abstract class a_read_model_whose_replay_table_is_another_read_models<THarness> : an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    protected int _registeredReads;

    protected static string VictimTable => ReplayContainerNames.ReplayFor(ContainerName);

    protected abstract THarness CreateProviderHarness();

    protected sealed override THarness CreateSqlHarness()
    {
        var harness = CreateProviderHarness();
        ReadModelDefinition[] registered = [CreateReadModelDefinition(), VictimDefinition()];
        harness.RegisteredReadModels = () =>
        {
            _registeredReads++;
            return Task.FromResult<IEnumerable<ReadModelDefinition>>(registered);
        };
        return harness;
    }

    protected Task<int?> PrimaryCount() => StoredCount(ContainerName);

    protected Task<int?> VictimCount() => StoredCount(VictimTable);

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
        var victim = _sqlHarness.CreateSink(VictimDefinition());
        await victim.ApplyChanges(_key, ChangesetSettingCountTo(7), 41UL);
        _sink = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _registeredReads = 0;
    }

    ReadModelDefinition VictimDefinition() => CreateReadModelDefinition() with { Identifier = "victim", ContainerName = VictimTable };
}
