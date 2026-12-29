// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout;

/// <summary>
/// Reproduces Cratis/Chronicle#7382: a client that stopped while a handler was running kept its connection open past the
/// time the kernel waits for the handler, so the kernel recorded a failed partition instead of delivering the event again.
/// </summary>
/// <param name="fixture">The fixture.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_client_stops(ChronicleFixture fixture)
{
    [Fact]
    public Task should_deliver_the_event_to_a_reactor_again_without_a_failed_partition() =>
        StopDuringDelivery(SubscriberTimeouts.StoppingReactorStore, gate => new WorkReactor(gate));

    [Fact]
    public Task should_deliver_the_event_to_a_reducer_again_without_a_failed_partition() =>
        StopDuringDelivery(SubscriberTimeouts.StoppingReducerStore, gate => new WorkReducer(gate));

    async Task StopDuringDelivery(string eventStore, Func<DeliveryGate, object> createObserver)
    {
        Assert.SkipUnless(fixture.Options.Mode == ChronicleRuntimeMode.OutOfProcess, "The client has to own a gRPC connection to the kernel.");
        var interrupted = new DeliveryGate();
        var redelivered = new DeliveryGate();
        redelivered.Open();
        using var successor = await WorkClient.Connect(fixture, eventStore, createObserver(redelivered));
        using var stopping = await WorkClient.Connect(fixture, eventStore, createObserver(interrupted));

        try
        {
            await stopping.Subscribe();
            await stopping.WaitTillActive();
            var appended = await stopping.Store.EventLog.Append("work", new WorkRequested("first"));
            appended.IsSuccess.ShouldBeTrue();
            await interrupted.WaitTillEntered();

            // A second into the delivery, the full wait of a stopping client would end a second after the kernel gives up.
            await ReadinessWait.ObserveFor(successor.GetFailedPartitions, TimeSpan.FromSeconds(1));
            var elapsed = Stopwatch.StartNew();
            await Task.Run(stopping.Dispose);
            Console.WriteLine($"{eventStore}: the client stopped in {elapsed.Elapsed}");

            // Until well after the kernel would have given up. Nobody is subscribed, so a recorded failure stays.
            var failedPartitions = await ReadinessWait.ObserveFor(successor.GetFailedPartitions, SubscriberTimeouts.Timeout + TimeSpan.FromSeconds(3));
            failedPartitions.ShouldBeEmpty();
        }
        finally
        {
            interrupted.Open();
        }

        await successor.Subscribe();
        await redelivered.WaitTillEntered();
    }
}
