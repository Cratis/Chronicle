// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_writing_state;

/// <summary>
/// The context that changes the state of a customer twice.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class changing_state_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public string ReasonServingIsRefused = string.Empty;

    async Task Because()
    {
        await Start();
        await Append(new CustomerRegistered("Alice", 30));
        var renamed = await Append(new CustomerRenamed("Alicia"));
        await WaitUntilObserved(renamed);
        await Service.WaitForCalls(UpsertOperation, 2);
        ReasonServingIsRefused = await ReasonServingTheReadModelIsRefused();
    }
}

/// <summary>
/// A real kernel stores the state of a read model in a service it reaches over a real connection, reads it back from there, and
/// sends the idempotency key and the correlation id with every write.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_state_changes<TContext>(TContext context) : Given<TContext>(context)
    where TContext : changing_state_context
{
    RecordedCall[] Upserts => [.. Context.Service.Calls.Where(_ => _.Operation == Context.UpsertOperation)];

    [InProcessFact] public void should_hold_the_latest_state_in_the_service() => Context.NameHeldByService().ShouldEqual("Alicia");
    [InProcessFact] public void should_refuse_to_serve_the_read_model_and_say_where_it_is() => Context.ReasonServingIsRefused.ShouldContain("stored in the external service 'Customers'");
    [InProcessFact] public void should_have_read_the_service_before_writing_to_it() => Context.Service.Calls[0].Operation.ShouldEqual(Context.ReadOperation);
    [InProcessFact] public void should_send_an_idempotency_key_with_every_write() => Upserts.All(_ => !string.IsNullOrWhiteSpace(_.IdempotencyKey)).ShouldBeTrue();
    [InProcessFact] public void should_send_the_correlation_id_with_every_write() => Upserts.All(_ => !string.IsNullOrWhiteSpace(_.CorrelationId)).ShouldBeTrue();
    [InProcessFact] public void should_use_a_different_idempotency_key_for_every_event() => Upserts.Select(_ => _.IdempotencyKey).Distinct().Count().ShouldEqual(2);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_the_state_changes<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : changing_state_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_the_state_changes<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : changing_state_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_the_state_changes<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : changing_state_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_the_state_changes<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : changing_state_context(fixture, true, ReadModelKind.Reducer);
}
