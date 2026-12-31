// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout.given;

/// <summary>
/// A client whose handler holds an event for as long as the specification runs, and a second client that is connected but not subscribed.
/// </summary>
/// <remarks>
/// Reproduces Cratis/Chronicle#7382: a client that stopped while a handler was running kept its connection open past the
/// time the kernel waits for the handler, so the kernel recorded a failed partition instead of delivering the event again.
/// Each specification has an event store of its own and a single fact, because every fact runs the whole scenario.
/// </remarks>
/// <param name="fixture">The fixture.</param>
/// <param name="eventStore">The event store of the specification.</param>
/// <param name="createObserver">Creates the observer handling the event, for a gate.</param>
public abstract class a_delivery_in_progress(ChronicleFixture fixture, string eventStore, Func<DeliveryGate, object> createObserver) : Specifications.Specification
{
    public const string RequiresOutOfProcess = "The client has to own a gRPC connection to the kernel.";

    protected FailedPartition[] _failedPartitions;
    protected bool _isDeliveredAgain;
    readonly DeliveryGate _interrupted = new();
    readonly DeliveryGate _redelivered = new();
    WorkClient? _client;
    WorkClient? _successor;

    public static bool IsOutOfProcess => ChronicleRuntimeOptions.Parse().Mode == ChronicleRuntimeMode.OutOfProcess;

    async Task Establish()
    {
        _redelivered.Open();
        _successor = await WorkClient.Connect(fixture, eventStore, createObserver(_redelivered));
        _client = await WorkClient.Connect(fixture, eventStore, createObserver(_interrupted));
        await _client.Subscribe();
        await _client.WaitTillActive();
        var appended = await _client.Store.EventLog.Append("work", new WorkRequested("first"));
        appended.IsSuccess.ShouldBeTrue();
        (await _interrupted.IsEnteredWithin(TimeSpan.FromSeconds(60))).ShouldBeTrue();
    }

    void Destroy()
    {
        _interrupted.Open();
        _client?.Dispose();
        _successor?.Dispose();
    }

    protected async Task StopTheClientAndStartItsSuccessor()
    {
        var elapsed = Stopwatch.StartNew();
        await Task.Run(_client!.Dispose);
        Console.WriteLine($"{eventStore}: the client stopped in {elapsed.Elapsed}");

        // Until well after the kernel would have given up. Nobody is subscribed, so a recorded failure stays.
        _failedPartitions = await ReadinessWait.ObserveFor(_successor!.GetFailedPartitions, SubscriberTimeouts.Timeout + TimeSpan.FromSeconds(3));
        await _successor.Subscribe();
        _isDeliveredAgain = await _redelivered.IsEnteredWithin(TimeSpan.FromSeconds(60));
    }

    /// <summary>
    /// Waits well below the default subscriber timeout of 30 seconds, so only the configured timeout can record the failure.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task WaitForAFailedPartition() =>
        _failedPartitions = await ReadinessWait.Until(_successor!.GetFailedPartitions, partitions => partitions.Length > 0, TimeSpan.FromSeconds(15));
}
