// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_withdrawing;

public class with_a_matching_touch : given.a_manager_over_several_namespaces
{
    IEventSequence _sequence;

    void Establish()
    {
        _sequence = Substitute.For<IEventSequence>();
        _silo.AddProbe<IEventSequence>(_ => _sequence);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_append_only_when_the_subscription_tail_matches(bool matches)
    {
        var id = new EventStoreSubscriptionId(SubscriptionName);
        var expected = EventSequenceNumber.First;
        var actual = matches ? expected : expected.Next();
        var touch = await _manager.GetTouch(id);
        EventToAppend[] events = [new(EventSourceType.Default, id.Value, EventStreamType.All, EventStreamId.Default, typeof(EventStoreSubscriptionRemoved).GetEventType(), [], new())];
        _sequence.AppendMany(events, Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Identity.System, Arg.Any<ConcurrencyScopes>())
            .Returns(call =>
            {
                var scopes = call.Arg<ConcurrencyScopes>();
                var scope = scopes.GetFor(id.Value);
                scopes.Scopes.Count.ShouldEqual(1);
                scope.EventSourceId.ShouldBeTrue();
                scope.SequenceNumber.ShouldEqual(expected);
                scope.EventTypes!.ToHashSet().SetEquals(EventStoreSubscriptionProvenance.ScopeTypes).ShouldBeTrue();
                return scope.SequenceNumber == actual
                    ? new AppendManyResult { CorrelationId = call.Arg<CorrelationId>(), SequenceNumbers = [actual.Next()], ConcurrencyCheckPerformed = true }
                    : AppendManyResult.Failed(call.Arg<CorrelationId>(), [new ConcurrencyViolation(id.Value, scope.SequenceNumber, actual)]);
            });

        (await _manager.TryAppendWithdrawal(id, (expected, touch.ActivationId, touch.Counter), events, Identity.System)).ShouldEqual(matches);
        await _sequence.Received(1).AppendMany(events, Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Identity.System, Arg.Any<ConcurrencyScopes>());
    }
}
