// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_retrying_an_event;

public class and_storing_the_changeset_failed : given.a_retried_root_event
{
    long _count;

    void Establish() => _changesetStorage
        .Save(Arg.Any<ReadModelContainerName>(), Arg.Any<Key>(), Arg.Any<EventType>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CorrelationId>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>())
        .Returns(Task.FromException(new IOException("The changeset was not stored")), Task.CompletedTask);

    async Task Because()
    {
        await DeliverUntilItSucceeds(Event(_rootCreated, 1, new { name = "Root" }));
        _count = await StoredCount();
    }

    [Fact] void should_fail_the_first_delivery() => _failure.ShouldBeOfExactType<IOException>();
    [Fact] void should_have_saved_the_main_change_in_the_first_delivery() => _countAfterFailure.ShouldEqual(1L);
    [Fact] void should_count_the_event_once() => _count.ShouldEqual(1L);
}
