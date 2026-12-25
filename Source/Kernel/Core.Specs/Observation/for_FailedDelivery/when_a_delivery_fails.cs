// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_FailedDelivery;

public class when_a_delivery_fails : Specification
{
    const ulong Unavailable = ulong.MaxValue;

    [Theory]
    [InlineData(new[] { 42UL, 43UL }, 43UL, 42UL, 43UL)] // The last of two is reported as handled
    [InlineData(new[] { 42UL }, 42UL, Unavailable, 42UL)] // The only event is reported as handled
    [InlineData(new[] { 42UL, 43UL }, 50UL, 42UL, 43UL)] // An event above the last is reported as handled
    [InlineData(new[] { 42UL, 43UL, 44UL }, 42UL, 42UL, 43UL)] // An event below the last is reported as handled
    [InlineData(new[] { 41UL, 57UL }, 57UL, 41UL, 57UL)] // The last is reported as handled, with a gap before it
    [InlineData(new[] { 42UL, 43UL }, Unavailable, Unavailable, 42UL)] // Nothing is reported as handled
    public void should_fail_at_the_first_event_that_was_not_handled(ulong[] delivered, ulong reported, ulong expectedLastHandled, ulong expectedPosition)
    {
        var events = delivered.Select(_ => AppendedEvent.EmptyWithEventSequenceNumber(_)).ToArray();

        var lastHandled = FailedDelivery.LastHandled(reported, events);

        lastHandled.ShouldEqual(new EventSequenceNumber(expectedLastHandled));
        FailedDelivery.Position(lastHandled, events).ShouldEqual(new EventSequenceNumber(expectedPosition));
    }
}
