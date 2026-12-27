// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_storing_a_child_join_parents_changeset_is_cancelled : given.a_run_using_the_projection_pipeline
{
    static readonly Key _otherPartition = (Key)"another-partition";
    readonly OperationCanceledException _error = new("changeset storage cancelled");

    void Establish()
    {
        var parentKey = (Key)"parent";
        var children = PropertyPath.Root.AddArrayIndex("children");
        var identifier = new PropertyPath("id");
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)["id"] = "child";
        var parent = new ExpandoObject();
        ((IDictionary<string, object?>)parent)["children"] = new[] { child };
        _sink.FindKeysHoldingChild(Arg.Any<ChildRemovedFromAll>()).Returns(Task.FromResult<IReadOnlyCollection<Key>>([parentKey]));
        _sink.FindOrDefault(parentKey).Returns(parent);
        _sink.ApplyChangesWithResult(parentKey, Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), _event.Context.SequenceNumber, SinkWriteMode.Always)
            .Returns(SinkWriteResult.Applied([new FailedPartition(_otherPartition, 7UL)]));
        _changesets.Save(
            _projection.ReadModel.ContainerName,
            parentKey,
            _event.Context.EventType,
            _event.Context.SequenceNumber,
            _event.Context.CorrelationId,
            Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>()).Returns(Task.FromException(_error));

        var prepare = Substitute.For<ICanPerformProjectionPipelineStep>();
        var mappings = new ChildJoinMappings(
            _projection,
            _projection,
            [(_, _, _) => new PropertyDifference("name", null, "updated")],
            _ => new ArrayIndexer(children, identifier, "child"));
#pragma warning disable CA2012 // Configuring the substitute; the ValueTask is the stubbed call, not an operation to await
        prepare.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var context = call.Arg<ProjectionEventContext>();
            context.ChildJoinMappings.Add(mappings);
            return ValueTask.FromResult(context);
        });
#pragma warning restore CA2012
        UsePipeline(prepare, new SaveChanges(_sink, _changesets, false, NullLogger<SaveChanges>.Instance));
    }

    Task Because() => Deliver(ObservationOrigin.Live, _event);

    [Fact] async Task should_report_the_failure_collected_by_the_parent_write() =>
        await _observer.Received(1).PartitionFailed(_otherPartition, (EventSequenceNumber)7UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);

    [Fact] void should_keep_the_original_error() => _result.ExceptionMessages.ShouldEqual([_error.Message]);
}
