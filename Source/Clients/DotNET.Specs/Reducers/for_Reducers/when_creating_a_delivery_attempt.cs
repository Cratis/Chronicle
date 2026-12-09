// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Reducers.for_Reducers;

public class when_creating_a_delivery_attempt
{
    [Theory]
    [InlineData(42UL, ReplayState.None, 125UL, true)]
    [InlineData(42UL, ReplayState.None, 0UL, true)]
    [InlineData(0UL, ReplayState.None, 125UL, false)]
    [InlineData(42UL, ReplayState.BeginReplay, 125UL, false)]
    [InlineData(42UL, ReplayState.EndReplayPartition, 125UL, false)]
    void should_use_the_receipt_deadline_and_only_allow_rejection_of_identified_regular_deliveries(
        ulong deliveryId, ReplayState replayState, ulong deliveryWindow, bool canReject)
    {
        var receivedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        var delivery = new ReduceOperationMessage
        {
            DeliveryId = deliveryId,
            ReplayState = replayState,
            DeliverWithinMilliseconds = deliveryWindow
        };
        var attempt = Reducers.CreateDeliveryAttempt(delivery, receivedAt, () => Task.CompletedTask, Reject);

        attempt.Reject.ShouldEqual(canReject ? Reject : null);
        attempt.StaleAt.ShouldEqual(deliveryWindow == 0 ? null : receivedAt.AddMilliseconds(deliveryWindow));

        static Task Reject(DeliveryRejection _) => Task.CompletedTask;
    }
}
