// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

public abstract class and_the_read_model_table_is_removed<THarness> : given.a_read_model_written_exactly_once<THarness>
    where THarness : ISqlSinkHarness, new()
{
    bool _tableExists;
    bool _positionsRemain;

    async Task Because()
    {
        await _sink.Remove(ContainerName);
        _tableExists = await TableExists(ContainerName);
        var readModelKey = SinkAppliedPosition.Digest(CreateReadModelDefinition().Identifier.Value);
        await using var context = OpenInspectionContext();
        _positionsRemain = await context.SinkAppliedPositions.AnyAsync(position => position.ReadModelKey == readModelKey);
    }

    [Fact] public void should_leave_the_read_model_table_absent() => _tableExists.ShouldBeFalse();
    [Fact] public void should_remove_the_read_models_positions() => _positionsRemain.ShouldBeFalse();
}
