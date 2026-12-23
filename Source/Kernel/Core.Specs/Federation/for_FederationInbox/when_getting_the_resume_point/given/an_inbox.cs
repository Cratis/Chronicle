// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Federation.for_FederationInbox.when_getting_the_resume_point.given;

public class an_inbox : Specification
{
    protected readonly TimerClock _clock = new();
    protected FederationInbox _inbox;
    protected FederationBindingState _binding;
    protected Func<IEventCursor, Task<IEventCursor>>? _openPage;
    List<AppendedEvent> _events;

    void Establish()
    {
        _binding = new("binding", "logical-source", "https://producer.example:35100", string.Empty, "client", "remote", "Default", "local", "Default", FederationOrigin.Runtime);
        _events = [];

        var sequence = Substitute.For<IEventSequenceStorage>();
        sequence.GetTailSequenceNumber().Returns(_ => _events.MaxBy(@event => @event.Context.SequenceNumber.Value)?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable);
        sequence.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var start = call.ArgAt<EventSequenceNumber>(0);
                var end = call.ArgAt<EventSequenceNumber>(1);
                IEventCursor cursor = new ListEventCursor(_events.Where(@event => @event.Context.SequenceNumber >= start && @event.Context.SequenceNumber <= end));
                return _openPage?.Invoke(cursor) ?? Task.FromResult(cursor);
            });

        var storage = Substitute.For<IStorage>();
        storage.GetEventStore(_binding.TargetEventStore).GetNamespace(_binding.TargetNamespace)
            .GetEventSequence(new EventSequenceId($"{EventSequenceId.InboxPrefix}{_binding.LogicalSource}")).Returns(sequence);
        var casing = Substitute.For<INamespaceCasing>();
        casing.Canonicalize(_binding.TargetEventStore, _binding.TargetNamespace).Returns((EventStoreNamespaceName)_binding.TargetNamespace);
        _inbox = new(Substitute.For<IGrainFactory>(), storage, casing, _clock);
    }

    protected void AddNonFederatedEvent(ulong sequenceNumber) => AddEvent(sequenceNumber, new Causation(DateTimeOffset.UnixEpoch, "Subscription", new Dictionary<string, string>()));

    protected void AddFederatedEvent(ulong sequenceNumber, string origin, ulong sourceSequenceNumber, string logicalSource) =>
        AddEvent(sequenceNumber, FederationCausation.Create(origin, sourceSequenceNumber, logicalSource, DateTimeOffset.UnixEpoch));

    void AddEvent(ulong sequenceNumber, Causation causation)
    {
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber("order-created", sequenceNumber);
        _events.Add(@event with { Context = @event.Context with { Causation = [causation] } });
    }
}
