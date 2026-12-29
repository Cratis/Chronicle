// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

[Collection(PostgreSqlCollection.Name)]
public class and_a_truncated_backup_name_belongs_to_another_read_model_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    int? _otherCount;
    bool _otherPositionRemains;

    protected override int Length => 60;

    Task Establish() => WriteToOtherLiveTable(register: true);

    async Task Because()
    {
        await _sink.Remove(FirstBackup);
        _otherCount = await OtherLiveCount();
        var readModelKey = SinkAppliedPosition.Digest(OtherReadModel.Identifier.Value);
        await using var context = OpenInspectionContext();
        _otherPositionRemains = await context.SinkAppliedPositions.AnyAsync(position => position.ReadModelKey == readModelKey);
    }

    [Fact] void should_keep_the_other_read_models_row() => _otherCount.ShouldEqual(7);
    [Fact] void should_keep_the_other_read_models_position() => _otherPositionRemains.ShouldBeTrue();
}
