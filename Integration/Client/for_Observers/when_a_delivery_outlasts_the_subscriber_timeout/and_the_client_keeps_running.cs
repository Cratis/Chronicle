// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout;

[Collection(ChronicleCollection.Name)]
public class and_the_client_keeps_running(ChronicleFixture fixture)
{
    [Fact]
    public Task should_record_a_failed_partition_for_a_reactor() =>
        OutlastTimeout(SubscriberTimeouts.RunningReactorStore, gate => new WorkReactor(gate));

    [Fact]
    public Task should_record_a_failed_partition_for_a_reducer() =>
        OutlastTimeout(SubscriberTimeouts.RunningReducerStore, gate => new WorkReducer(gate));

    async Task OutlastTimeout(string eventStore, Func<DeliveryGate, object> createObserver)
    {
        Assert.SkipUnless(fixture.Options.Mode == ChronicleRuntimeMode.OutOfProcess, "The client has to own a gRPC connection to the kernel.");
        var gate = new DeliveryGate();
        using var client = await WorkClient.Connect(fixture, eventStore, createObserver(gate));

        try
        {
            await client.Subscribe();
            await client.WaitTillActive();
            var appended = await client.Store.EventLog.Append("work", new WorkRequested("first"));
            appended.IsSuccess.ShouldBeTrue();
            await gate.WaitTillEntered();

            var failedPartitions = await ReadinessWait.Until(client.GetFailedPartitions, partitions => partitions.Length > 0, TimeSpan.FromSeconds(30));
            failedPartitions.Length.ShouldEqual(1);
            failedPartitions[0].Attempts.First().Kind.ShouldEqual(FailureKind.Timeout);
        }
        finally
        {
            gate.Open();
        }
    }
}
