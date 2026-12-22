// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventGenerationRelease.when_releasing;

public class and_delivering_outside_the_kernel : given.a_release_boundary
{
    void Establish() =>
        _metadata.ReleaseReportingErasedPropertiesForDelivery(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call =>
            {
                var content = (JsonObject)((JsonObject)call[4]).DeepClone();
                var property = content.Single().Key;
                content[property] = string.Empty;
                IReadOnlyList<string> erased = [property];
                return (content, erased);
            });

    async Task Because() => _result = await _release.ReleaseForDelivery(_event.Context.EventStore, [_pin], _schemas, [_event]);

    [Fact] void should_deliver_the_pinned_generation() => _result[0].Context.EventType.ShouldEqual(_pin);
    [Fact] void should_remove_the_generations() => _result[0].GenerationalContent.ShouldBeEmpty();
    [Fact] void should_remove_the_generational_hashes() => _result[0].GenerationalHashes.ShouldBeEmpty();
    [Fact] void should_remove_the_hash() => _result[0].Context.Hash.ShouldEqual(EventHash.NotSet);
    [Fact] void should_mark_history_as_withheld() => _result[0].HistoryWithheld.ShouldBeTrue();
}
