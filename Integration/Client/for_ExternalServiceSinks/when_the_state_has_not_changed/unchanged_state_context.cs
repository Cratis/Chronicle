// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_the_state_has_not_changed;

/// <summary>
/// The context that changes a customer in a way that leaves the state it computes as it was.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class unchanged_state_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    async Task Because()
    {
        await Start();
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(UpsertOperation, 1);

        // The name is what it already is, so the state computed is what the service reads back.
        var renamed = await Append(new CustomerRenamed("Alice"));
        await WaitUntilObserved(renamed);
    }
}

/// <summary>
/// Echo protection: the computed state is compared with the state read back from the service, and nothing is written when they are
/// equal, which is what ends a change that comes back through a capture.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_computed_state_equals_what_the_service_holds<TContext>(TContext context) : Given<TContext>(context)
    where TContext : unchanged_state_context
{
    [InProcessFact] public void should_have_written_the_state_once() => Context.Service.Calls.Count(_ => _.Operation == Context.UpsertOperation).ShouldEqual(1);
    [InProcessFact] public void should_have_read_the_service_for_both_events() => Context.Service.Calls.Count(_ => _.Operation == Context.ReadOperation).ShouldBeGreaterThanOrEqual(2);
    [InProcessFact] public void should_still_hold_the_state() => Context.NameHeldByService().ShouldEqual("Alice");
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_the_computed_state_equals_what_the_service_holds<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : unchanged_state_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_the_computed_state_equals_what_the_service_holds<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : unchanged_state_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_the_computed_state_equals_what_the_service_holds<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : unchanged_state_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_the_computed_state_equals_what_the_service_holds<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : unchanged_state_context(fixture, true, ReadModelKind.Reducer);
}
