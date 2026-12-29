// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout.and_the_client_keeps_running;

[Collection(ChronicleCollection.Name)]
public class while_a_reducer_handles_an_event(ChronicleFixture fixture)
    : given.a_delivery_in_progress(fixture, SubscriberTimeouts.RunningReducerStore, gate => new WorkReducer(gate))
{
    Task Because() => WaitForAFailedPartition();

    [Fact(Skip = RequiresOutOfProcess, SkipType = typeof(given.a_delivery_in_progress), SkipUnless = nameof(IsOutOfProcess))]
    void should_record_the_timeout_as_a_failed_partition() =>
        _failedPartitions.Single().Attempts.First().Kind.ShouldEqual(FailureKind.Timeout);
}
