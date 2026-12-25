// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ImpossibleObservations;

public class when_checking_a_result : Specification
{
    const ulong Unavailable = ulong.MaxValue;

    [Theory]
    [InlineData(ObserverSubscriberState.Ok, 9UL)]
    [InlineData(ObserverSubscriberState.Failed, 9UL)]
    [InlineData(ObserverSubscriberState.Deferred, 9UL)]
    [InlineData(ObserverSubscriberState.Failed, 6UL)]
    [InlineData(ObserverSubscriberState.Failed, Unavailable - 1)]
    void should_recognize_an_impossible_observation(ObserverSubscriberState state, ulong reported) => Check(state, reported).ShouldBeTrue();

    [Theory]
    [InlineData(ObserverSubscriberState.Ok, 8UL)]
    [InlineData(ObserverSubscriberState.Failed, 7UL)]
    [InlineData(ObserverSubscriberState.Failed, 8UL)]
    [InlineData(ObserverSubscriberState.Ok, 6UL)]
    [InlineData(ObserverSubscriberState.Deferred, 6UL)]
    [InlineData(ObserverSubscriberState.Failed, Unavailable)]
    void should_accept_a_possible_observation(ObserverSubscriberState state, ulong reported) => Check(state, reported).ShouldBeFalse();

    static bool Check(ObserverSubscriberState state, ulong reported) => new ObserverSubscriberResult(state, reported, [], string.Empty).HasImpossibleObservation(7UL, 8UL);
}
