// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_staging_and_clearing_the_pending_key : Specification
{
    IGrainFactory _grainFactory;
    FederationCertificateRegistry _registry;
    FederationPendingKeyStaged _staged;
    FederationPendingKeyStaged? _afterStaging;
    FederationPendingKeyStaged? _afterClearing;

    void Establish()
    {
        var events = Substitute.For<IEventSequenceStorage>();
        events.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(EventSequenceNumber.Unavailable);
        var eventStore = Substitute.For<IEventStoreStorage>();
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        @namespace.GetEventSequence(EventSequenceId.Log).Returns(events);
        eventStore.GetNamespace(EventStoreNamespaceName.Default).Returns(@namespace);
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore(EventStoreName.System).Returns(eventStore);

        _grainFactory = Substitute.For<IGrainFactory>();
        _registry = new(storage, _grainFactory, Substitute.For<IEventSerializer>());
        _staged = new("enrollment", DateTimeOffset.UtcNow, "staging", "AAAA");
    }

    async Task Because()
    {
        await _registry.Append("slot", _staged);
        _afterStaging = await _registry.GetPendingKey();
        await _registry.Append("slot", new FederationPendingKeyCleared());
        _afterClearing = await _registry.GetPendingKey();
    }

    [Fact] void should_hold_the_staged_key() => _afterStaging.ShouldEqual(_staged);
    [Fact] void should_forget_it_when_cleared() => _afterClearing.ShouldBeNull();
    [Fact] void should_keep_the_new_event_types_out_of_the_event_log_of_a_mixed_version_cluster() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
