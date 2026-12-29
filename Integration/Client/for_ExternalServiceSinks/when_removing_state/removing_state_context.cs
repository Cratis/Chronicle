// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_removing_state;

/// <summary>
/// The context that registers a customer and then removes it.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class removing_state_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public bool HeldBeforeRemoval;

    async Task Because()
    {
        await Start();
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(UpsertOperation, 1);
        HeldBeforeRemoval = NameHeldByService() == "Alice";
        var removed = await Append(new CustomerRemoved());
        await WaitUntilObserved(removed);
        await Service.WaitForCalls(RemoveOperation, 1);
    }
}

/// <summary>
/// Removing a read model instance removes it from the service, with the idempotency key and the correlation id.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_instance_is_removed<TContext>(TContext context) : Given<TContext>(context)
    where TContext : removing_state_context
{
    RecordedCall Removal => Context.Service.Calls.Single(_ => _.Operation == Context.RemoveOperation);

    [InProcessFact] public void should_have_held_the_state_before_removing_it() => Context.HeldBeforeRemoval.ShouldBeTrue();
    [InProcessFact] public void should_remove_the_instance_from_the_service() => Context.NameHeldByService().ShouldBeNull();
    [InProcessFact] public void should_remove_the_instance_by_its_key() => Removal.Key.ShouldEqual(Context.Source.Value);
    [InProcessFact] public void should_send_an_idempotency_key_with_the_removal() => Removal.IdempotencyKey.ShouldNotBeEmpty();
    [InProcessFact] public void should_send_the_correlation_id_with_the_removal() => Removal.CorrelationId.ShouldNotBeEmpty();
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_the_instance_is_removed<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : removing_state_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_the_instance_is_removed<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : removing_state_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_the_instance_is_removed<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : removing_state_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_the_instance_is_removed<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : removing_state_context(fixture, true, ReadModelKind.Reducer);
}
