// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverDeliveryAudience;

public class when_deciding_whether_delivery_leaves_the_kernel : Specification
{
    [Theory]
    [InlineData(ObserverSubscriptionKind.ClientReactor, true)]
    [InlineData(ObserverSubscriptionKind.ClientReducer, true)]
    [InlineData(ObserverSubscriptionKind.Webhook, true)]
    [InlineData(ObserverSubscriptionKind.None, false)]
    [InlineData(ObserverSubscriptionKind.Projection, false)]
    [InlineData(ObserverSubscriptionKind.CollapsingProjection, false)]
    [InlineData(ObserverSubscriptionKind.KernelReactor, false)]
    [InlineData(ObserverSubscriptionKind.EventStoreSubscription, false)]
    [InlineData(ObserverSubscriptionKind.PatternCapture, false)]
    [InlineData(null, false)]
    public void should_decide_by_subscriber_kind(ObserverSubscriptionKind? kind, bool expected) =>
        ObserverDeliveryAudience.IsOutsideKernel(kind).ShouldEqual(expected);
}
