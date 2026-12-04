// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Sinks.for_EventSequenceSink.when_applying_changes;

public class and_the_system_destination_has_a_server_owned_type : given.a_sink
{
    IEnumerable<FailedPartition> _failures;

    protected override EventSequenceId? Configured => EventSequenceId.System;

    void Establish()
    {
        var store = Substitute.For<IEventStoreStorage>();
        store.EventTypes.GetFor(Arg.Any<IEnumerable<EventTypeId>>()).Returns([new EventTypeSchema(Target, EventTypeOwner.Server, EventTypeSource.Code, new JsonSchema())]);
        _destinations.Storage.GetEventStore(Store).Returns(store);
    }

    async Task Because() => _failures = await _sink.ApplyChanges("customer-1", Fold(new(), 10, 1, 5), 5);

    [Fact] void should_report_a_failed_partition() => _failures.Count().ShouldEqual(1);
    [Fact] void should_not_append_anything() => _destinations.AppendAttempts.ShouldEqual(0);
}
