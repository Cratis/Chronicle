// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

/// <summary>
/// The measured defect, in the path that produced it: forwarding copies the subject's key into the target event
/// store whenever the target holds none - and holding none is exactly the state an erasure creates. An event
/// travelling into an erased event store used to reinstate the pre-erasure key material and make already-shredded
/// personal data readable again.
/// </summary>
/// <remarks>
/// The copy is skipped and the event is still forwarded. Forwarding an erased subject's non-PII facts is not the
/// problem; putting their key back is. An event that does carry PII fails at the append instead, because the
/// target store refuses to provision a key for a subject it has fenced.
/// </remarks>
public class and_the_target_event_store_erased_the_subject : Specification
{
    static readonly Subject _explicitSubject = "person-123";

    TestKitSilo _silo = null!;
    EventStoreSubscriptionObserverSubscriber _subscriber = null!;
    IEventSequence _inboxSequence = null!;
    IEncryptionKeyStorage _encryptionKeyStorage = null!;
    ObserverSubscriberResult _result = null!;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        _silo.AddNamespaceCasing();
        var storage = Substitute.For<IStorage>();
        await given.registered_target_event_types.Register(storage, "event-type-id");
        storage.GetEventStore("Lobby").EventStoreSubscriptions.Get("subscription").Returns(new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition("subscription", "Admin", [new("event-type-id", EventTypeGeneration.First)]));
        _silo.AddService(storage);
        _silo.AddService(Substitute.For<IEventGenerationRelease>());
        _silo.AddService(new JsonSerializerOptions());
        _silo.AddService(Substitute.For<ILogger<EventStoreSubscriptionObserverSubscriber>>());

        _encryptionKeyStorage = Substitute.For<IEncryptionKeyStorage>();
        _encryptionKeyStorage.HasFor("Lobby", EventStoreNamespaceName.Default, Arg.Any<EncryptionKeyIdentifier>()).Returns(false);
        _encryptionKeyStorage.GetErasureForRelease("Lobby", EventStoreNamespaceName.Default, Arg.Any<EncryptionKeyIdentifier>())
            .Returns(new EncryptionKeyErasure(EncryptionKeyRevision.Initial, ["a-fingerprint"], NewKeyAllowed: false));
        _encryptionKeyStorage.TryGetLatestFor("Admin", EventStoreNamespaceName.Default, Arg.Any<EncryptionKeyIdentifier>())
            .Returns(new EncryptionKeyAtRevision(new([1, 2, 3], [4, 5, 6]), EncryptionKeyRevision.Initial));
        _silo.AddService(_encryptionKeyStorage);

        _inboxSequence = Substitute.For<IEventSequence>();
        _inboxSequence.AppendForwardedFromSubscription(
            Arg.Any<EventToAppend>(),
            Arg.Any<IdempotencyKey>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Concepts.Identities.Identity>(),
            Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>()).Returns(new IdempotentAppendResult(AppendResult.Success(CorrelationId.New(), 1UL)));
        _silo.AddProbe(_ => _inboxSequence);

        var subscriberKey = new ObserverSubscriberKey(
            new ObserverId("subscription"),
            new EventStoreName("Admin"),
            EventStoreNamespaceName.Default,
            EventSequenceId.Outbox,
            new EventSourceId("partition-1"),
            "127.0.0.1:11111@1");
        _subscriber = await _silo.CreateGrainAsync<EventStoreSubscriptionObserverSubscriber>(subscriberKey.ToString());
    }

    async Task Because()
    {
        dynamic content = new ExpandoObject();
        content.message = "hello";

        var context = EventContext.From(
            new EventStoreName("Admin"),
            EventStoreNamespaceName.Default,
            new EventType("event-type-id", EventTypeGeneration.First),
            EventSourceType.Default,
            new EventSourceId("source-1"),
            EventStreamType.All,
            EventStreamId.Default,
            42UL,
            CorrelationId.New(),
            subject: _explicitSubject);

        _result = await _subscriber.OnNext(
            new Key("partition", ArrayIndexers.NoIndexers),
            [new AppendedEvent(context, content)],
            new ObserverSubscriberContext("Lobby"));
    }

    [Fact]
    Task should_not_copy_the_erased_subjects_key_into_the_target_event_store() =>
        _encryptionKeyStorage.DidNotReceive().GetOrAddFor(
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<EncryptionKeyIdentifier>(),
            Arg.Any<EncryptionKey>());

    [Fact]
    Task should_not_even_read_the_key_from_the_source_event_store() =>
        _encryptionKeyStorage.DidNotReceive().TryGetLatestFor(
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<EncryptionKeyIdentifier>());

    [Fact]
    void should_still_forward_the_event() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);

    [Fact]
    Task should_append_the_event_to_the_inbox() =>
        _inboxSequence.Received(1).AppendForwardedFromSubscription(
            Arg.Any<EventToAppend>(),
            Arg.Any<IdempotencyKey>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Concepts.Identities.Identity>(),
            Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>());
}
