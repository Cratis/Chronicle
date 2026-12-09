// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.EventStores;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

/// <summary>
/// A kernel that is struggling refuses one stage of a registration, not all of it. Sending it again what it already
/// accepted adds load to the kernel the retry is waiting on.
/// </summary>
public class and_a_stage_is_refused_at_first : given.an_event_store_with_a_projection_that_cannot_be_built
{
    int _readModelAttempts;
    Exception _thrown;

    void Establish()
    {
        _registrationRetry.MaxAttempts = 3;
        _clientArtifacts.Projections.Returns([typeof(BuildableProjection)]);
        _eventStore.ReadModels.Register().Returns(_ => ++_readModelAttempts < 3 ? Task.FromException(new("Response did not arrive on time")) : Task.CompletedTask);
    }

    async Task Because()
    {
        await _projections.Discover();
        _thrown = await Catch.Exception(_eventStore.RegisterAll);
    }

    [Fact] void should_succeed() => _thrown.ShouldBeNull();
    [Fact] void should_send_the_refused_stage_until_it_is_accepted() => _readModelAttempts.ShouldEqual(3);
    [Fact] void should_ensure_the_event_store_once() => _servicesAccessor.Services.EventStores.Received(1).EnsureEventStore(Arg.Any<EnsureEventStoreRequest>());
    [Fact] void should_send_the_accepted_event_types_once() => _eventStore.EventTypes.Received(1).Register();
    [Fact] void should_send_the_accepted_event_sources_once() => _eventStore.EventSources.Received(1).Register();
    [Fact] void should_send_the_stages_after_the_refused_one_once() => _eventStore.Seeding.Received(1).Register();
}
