// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_replaying_state;

/// <summary>
/// The context that replays a read model whose service has lost its data.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class replaying_lost_state_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public string?[] KeysBeforeReplay = [];
    public string?[] KeysSentByReplay = [];
    public bool Replayable;

    async Task Because()
    {
        await Start();
        await Append(new CustomerRegistered("Alice", 30));
        var renamed = await Append(new CustomerRenamed("Alicia"));
        await WaitUntilObserved(renamed);
        await Service.WaitForCalls(UpsertOperation, 2);
        KeysBeforeReplay = [.. Service.Calls.Where(_ => _.Operation == UpsertOperation).Select(_ => _.IdempotencyKey)];

        Service.LoseState();
        await Replay();
        await Service.WaitForCalls(UpsertOperation, 3);
        KeysSentByReplay = [.. Service.Calls.Where(_ => _.Operation == UpsertOperation).Skip(KeysBeforeReplay.Length).Select(_ => _.IdempotencyKey)];
        Replayable = await IsObserverReplayable();
    }
}

/// <summary>
/// A replay that is allowed sends the state to the service again, with the idempotency keys it was first sent with, so a service
/// honoring them does not apply a write twice.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_service_lost_the_state<TContext>(TContext context) : Given<TContext>(context)
    where TContext : replaying_lost_state_context
{
    [InProcessFact] public void should_send_the_state_again() => Context.KeysSentByReplay.ShouldNotBeEmpty();
    [InProcessFact] public void should_send_it_with_the_idempotency_keys_it_was_first_sent_with() => Context.KeysSentByReplay.All(_ => Context.KeysBeforeReplay.Contains(_)).ShouldBeTrue();
    [InProcessFact] public void should_hold_the_latest_state_in_the_service_again() => Context.NameHeldByService().ShouldEqual("Alicia");
    [InProcessFact] public void should_leave_the_observer_replayable() => Context.Replayable.ShouldBeTrue();
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_the_service_lost_the_state<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_lost_state_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_the_service_lost_the_state<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_lost_state_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_the_service_lost_the_state<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_lost_state_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_the_service_lost_the_state<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_lost_state_context(fixture, true, ReadModelKind.Reducer);
}
