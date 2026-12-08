// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.given;

public abstract class a_read_model_with_an_unrelated_neighbour<THarness> : an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    protected int _registeredReads;

    protected abstract THarness CreateProviderHarness();

    protected sealed override THarness CreateSqlHarness()
    {
        var harness = CreateProviderHarness();
        var main = CreateReadModelDefinition();
        ReadModelDefinition[] registered = [main, main with { Identifier = "other", ContainerName = "other_read_models" }];
        harness.RegisteredReadModels = () =>
        {
            _registeredReads++;
            return Task.FromResult<IEnumerable<ReadModelDefinition>>(registered);
        };
        return harness;
    }

    Task Establish() => _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
}
