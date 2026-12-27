// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Storage.Changes;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

/// <summary>
/// The waiting change comes from the event source whose buffered write fails, and an event of another event source saves it.
/// The stored change may only be removed when it has been written.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_waiting_change_is_saved_while_another_writer_flushes_a_failing_write(MongoDBFixture fixture) : given.a_failing_flush_started_by_another_writer(fixture)
{
    const ulong SavingEvent = 1001UL;
    static readonly EventSourceId _savingEventSource = "saving-source";
    readonly ProjectionFutureId _waiting = ProjectionFutureId.New();
    IProjectionFutures _futures;
    SaveChanges _step;
    ProjectionEventContext _firstAttempt;
    ProjectionEventContext _retry;
    int _resolvedByFirstAttempt;
    int _resolved;
    bool _writtenByFirstAttempt;

    void Establish()
    {
        _futures = Substitute.For<IProjectionFutures>();
        _futures.ResolveFuture(_waiting).Returns(_ =>
        {
            _resolved++;
            return Task.CompletedTask;
        });
        _step = new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance, _futures);
    }

    async Task Because()
    {
        await DuringTheFlush(async () => _firstAttempt = await SaveWaitingChange());
        _resolvedByFirstAttempt = _resolved;
        _writtenByFirstAttempt = await Document(_futureKey) is not null;
        await _collection.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", "existing"));
        _retry = await SaveWaitingChange();
    }

    [Fact] void should_not_write_the_waiting_change_while_its_event_source_has_failed() => _writtenByFirstAttempt.ShouldBeFalse();
    [Fact] void should_keep_the_waiting_change_after_the_failure() => _resolvedByFirstAttempt.ShouldEqual(0);
    [Fact] void should_fail_the_event_that_saves_it() => _firstAttempt.FailedPartitions.Single(failure => Equals(failure.EventSourceId.Value, _savingEventSource.Value)).EventSequenceNumber.Value.ShouldEqual(SavingEvent);
    [Fact] void should_report_the_failed_event_source_once() => _firstAttempt.FailedPartitions.Concat(_failuresOfTheOtherWriter).Single(failure => Equals(failure.EventSourceId.Value, _eventSourceId.Value)).EventSequenceNumber.Value.ShouldEqual(1UL);
    [Fact] void should_succeed_when_the_event_is_retried() => _retry.FailedPartitions.ShouldBeEmpty();
    [Fact] async Task should_write_the_waiting_change_when_the_event_is_retried() => (await Document(_futureKey))!["count"].AsInt32.ShouldEqual(2000);
    [Fact] void should_remove_the_waiting_change_once() => _resolved.ShouldEqual(1);

    async Task<ProjectionEventContext> SaveWaitingChange()
    {
        var @event = new AppendedEvent(EventContext.EmptyWithEventSourceId(_savingEventSource) with { SequenceNumber = SavingEvent }, new ExpandoObject());
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), @event, new ExpandoObject());
        var context = new ProjectionEventContext(_futureKey, @event, changeset, ProjectionOperationType.None, NeedsInitialState: false);
        context.AddPendingFutureSave(_futureKey, ChangesFrom(2000), _waiting);
        return await _step.Perform(Substitute.For<EngineProjection>(), context);
    }
}
