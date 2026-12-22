// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Sinks.for_EventSequenceSink.when_applying_changes;

public class and_an_exactly_once_retry_cannot_be_proven_applied : given.a_sink
{
    Exception _error;

    async Task Establish()
    {
        _destinations.PublicationLookupUnavailable = true;
        _destinations.LoseNextAcknowledgement = true;
        var error = await Catch.Exception(() => _sink.ApplyChanges("customer-1", Fold(new(), 10, 1, 5), 5, SinkWriteMode.ExactlyOnce));
        error.ShouldBeOfExactType<TimeoutException>();
        await _sink.ApplyChanges("customer-1", Fold((await _sink.FindOrDefault("customer-1"))!, 30, 2, 7), 7, SinkWriteMode.ExactlyOnce);
    }

    async Task Because()
    {
        var current = await _sink.FindOrDefault("customer-1");
        _error = await Catch.Exception(async () => await _sink.ApplyChanges("customer-1", Fold(current!, 40, 3, 5), 5, SinkWriteMode.ExactlyOnce));
    }

    [Fact] void should_refuse_the_unproven_retry() => _error.ShouldBeOfExactType<EventPublicationConflict>();
}
