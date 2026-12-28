// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

/// <summary>
/// The second attempt after a timeout is a new call, so it goes to the address that live delivery uses by then.
/// </summary>
public class and_a_collapsing_projection_gets_another_address_while_a_call_times_out : given.a_collapsing_projection_whose_subscription_changes_between_deliveries
{
    void Establish()
    {
        _jobStep.TransientRetryDelay = TimeSpan.Zero;

        // A page that cannot be prepared is delivered partition by partition, which is the only delivery the step tries a second time.
        var releases = 0;
        _eventCompliance.Configure()
            .Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(call => ++releases == 1
                ? Task.FromException<AppendedEvent[]>(new InvalidOperationException())
                : Task.FromResult(call.Arg<IEnumerable<AppendedEvent>>().ToArray()));
    }

    protected override void OnDelivered()
    {
        if (_addresses.Count == 1)
        {
            _observer.GetSubscription().Returns(SubscriptionAt(SecondAddress));
            throw new TimeoutException();
        }
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_try_again_at_the_new_address() => string.Join(", ", _addresses.Take(2)).ShouldEqual($"{FirstAddress}, {SecondAddress}");
}
