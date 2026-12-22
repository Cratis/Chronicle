// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Sinks.for_EventSequenceSink.when_applying_changes;

public class and_a_root_join_step_is_retried_after_its_publication_committed : given.a_sink
{
    Exception _error;
    IEnumerable<FailedPartition> _failures;

    async Task Establish()
    {
        _destinations.LoseNextAcknowledgement = true;
        var error = await Catch.Exception(() => ApplyRootJoin("customer-1", Fold(new(), 10, 1, 5)));
        error.ShouldBeOfExactType<TimeoutException>();
    }

    async Task Because()
    {
        var current = await _sink.FindOrDefault("customer-1");
        _error = await Catch.Exception(async () =>
            _failures = await ApplyRootJoin("customer-1", Fold(current!, 20, 2, 5)));
    }

    [Fact]
    void should_accept_the_retry()
    {
        _error.ShouldBeNull();
        _failures.ShouldBeEmpty();
    }

    [Fact] void should_not_attempt_another_append() => _destinations.AppendAttempts.ShouldEqual(1);
    [Fact] void should_keep_the_publications() => _destinations.Events(Store, Tenant, EventSequenceId.Outbox).Count.ShouldEqual(1);
    [Fact] void should_keep_the_original_total() => TotalOf(_destinations.Events(Store, Tenant, EventSequenceId.Outbox).Single().Content).ShouldEqual("10");

    async Task<IEnumerable<FailedPartition>> ApplyRootJoin(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset) =>
        (await ((ISink)_sink).ApplyRootJoinChanges(key, changeset, 5, new("projection", EventSequenceId.Log))).FailedPartitions;
}
