// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

public abstract class and_deleting_the_positions_fails<THarness> : given.a_read_model_with_a_failing_position_deletion<THarness>
    where THarness : ISqlSinkHarness, new()
{
    Exception? _error;
    int? _count;
    long? _position;

    [Fact] public void should_report_the_failure() => ReferenceEquals(_error, RebuildFailure).ShouldBeTrue();
    [Fact] public void should_keep_the_read_model_row() => _count.ShouldEqual(1);
    [Fact] public void should_keep_the_applied_position() => _position.ShouldEqual(10L);

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 10UL, SinkWriteMode.ExactlyOnce);
        FailAfterDeletingAppliedPosition();
    }

    async Task Because()
    {
        _error = await Catch.Exception(_sink.PrepareInitialRun);
        _count = await StoredCount(ContainerName);

        var readModelKey = SinkAppliedPosition.Digest(CreateReadModelDefinition().Identifier.Value);
        var partitionKey = SinkAppliedPosition.PartitionKeyIn(
            SinkAppliedPosition.DestinationPrefix("test-event-store", "test-namespace", ContainerName),
            $"{_key}");
        await using var context = OpenInspectionContext();
        _position = await context.SinkAppliedPositions
            .Where(position => position.ReadModelKey == readModelKey && position.PartitionKey == partitionKey)
            .Select(position => (long?)position.EventSequenceNumber)
            .SingleOrDefaultAsync();
    }
}
