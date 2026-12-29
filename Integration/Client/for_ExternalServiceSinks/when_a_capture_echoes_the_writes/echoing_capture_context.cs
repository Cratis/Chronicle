// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_a_capture_echoes_the_writes;

/// <summary>
/// The context that stores state in an HTTP service a capture polls, where what the capture reads is never what the service holds for
/// the key, so the state the capture appends is written, captured and appended again without settling.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class echoing_capture_context(ChronicleFixture fixture, ReadModelKind kind) : customers_context(fixture, false, kind)
{
    public int UpsertsBeforeTheLoop;
    public int UpsertsInTheLoop;
    public string[] Reasons = [];

    async Task Because()
    {
        await Start();
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(UpsertOperation, 1);
        UpsertsBeforeTheLoop = UpsertCount;

        Service.ShowNamesChanged = true;
        for (var cycle = 0; cycle < ExternalServiceEchoBreaker.Threshold + 3; cycle++)
        {
            var before = UpsertCount;
            if (cycle == 0)
            {
                await StartCapture();
            }
            else
            {
                await RunCaptureCycle();
            }

            // A cycle ends in a write, or in the partition being parked once the breaker has tripped.
            Reasons = await ReadinessWait.Until(FailureReasons, reasons => UpsertCount > before || reasons.Length > 0, TimeSpanFactory.DefaultTimeout());
            if (Reasons.Length > 0) break;
        }

        UpsertsInTheLoop = UpsertCount - UpsertsBeforeTheLoop;
    }

    int UpsertCount => Service.Calls.Count(_ => _.Operation == UpsertOperation);
}

/// <summary>
/// The circuit breaker ends a loop of writes and captures that does not converge: after a number of writes caused by a capture of the
/// service it writes to, it parks the partition instead of writing again.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_writes_come_back_changed<TContext>(TContext context) : Given<TContext>(context)
    where TContext : echoing_capture_context
{
    [InProcessFact] public void should_write_what_the_capture_appended_up_to_the_threshold() => Context.UpsertsInTheLoop.ShouldEqual(ExternalServiceEchoBreaker.Threshold);
    [InProcessFact] public void should_park_the_partition() => Context.Reasons.ShouldNotBeEmpty();
    [InProcessFact] public void should_say_that_the_circuit_breaker_parked_it() => Context.Reasons.Any(_ => _.Contains("circuit breaker")).ShouldBeTrue();
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_service_that_is_captured(and_a_projection_is_stored_in_a_service_that_is_captured.context context) : and_the_writes_come_back_changed<and_a_projection_is_stored_in_a_service_that_is_captured.context>(context)
{
    public class context(ChronicleFixture fixture) : echoing_capture_context(fixture, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_service_that_is_captured(and_a_reducer_is_stored_in_a_service_that_is_captured.context context) : and_the_writes_come_back_changed<and_a_reducer_is_stored_in_a_service_that_is_captured.context>(context)
{
    public class context(ChronicleFixture fixture) : echoing_capture_context(fixture, ReadModelKind.Reducer);
}
