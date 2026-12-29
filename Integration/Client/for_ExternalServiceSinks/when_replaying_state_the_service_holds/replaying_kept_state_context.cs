// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_replaying_state_the_service_holds;

/// <summary>
/// The context that replays a read model whose service still holds its state.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class replaying_kept_state_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public int UpsertsBeforeReplay;
    public int UpsertsAfterReplay;
    public int ReadsDuringReplay;
    public string?[] KeysBeforeReplay = [];
    public string?[] KeysSentByReplay = [];

    async Task Because()
    {
        await Start();
        await Append(new CustomerRegistered("Alice", 30));
        var renamed = await Append(new CustomerRenamed("Alicia"));
        await WaitUntilObserved(renamed);
        await Service.WaitForCalls(UpsertOperation, 2);
        UpsertsBeforeReplay = Service.Calls.Count(_ => _.Operation == UpsertOperation);
        KeysBeforeReplay = [.. Service.Calls.Where(_ => _.Operation == UpsertOperation).Select(_ => _.IdempotencyKey)];
        var readsBeforeReplay = Service.Calls.Count(_ => _.Operation == ReadOperation);

        await Replay();
        ReadsDuringReplay = Service.Calls.Count(_ => _.Operation == ReadOperation) - readsBeforeReplay;
        UpsertsAfterReplay = Service.Calls.Count(_ => _.Operation == UpsertOperation);
        KeysSentByReplay = [.. Service.Calls.Where(_ => _.Operation == UpsertOperation).Skip(UpsertsBeforeReplay).Select(_ => _.IdempotencyKey)];
    }
}

/// <summary>
/// A replay compares each state it computes with what the service holds, and writes only what differs. A reducer folds all the events
/// into the state the service holds, so it writes nothing. A projection computes the state after every event, so the first states it
/// passes through differ from the final one the service holds and are written, with the idempotency keys they were first written with.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_service_still_holds_the_state<TContext>(TContext context) : Given<TContext>(context)
    where TContext : replaying_kept_state_context
{
    [InProcessFact] public void should_read_the_service_while_replaying() => Context.ReadsDuringReplay.ShouldBeGreaterThan(0);
    [InProcessFact] public void should_write_only_what_the_replay_computes_differently_from_the_service() => (Context.UpsertsAfterReplay - Context.UpsertsBeforeReplay).ShouldEqual(Context.Kind == ReadModelKind.Reducer ? 0 : 2);
    [InProcessFact] public void should_send_only_idempotency_keys_it_sent_before() => Context.KeysSentByReplay.All(_ => Context.KeysBeforeReplay.Contains(_)).ShouldBeTrue();
    [InProcessFact] public void should_end_with_the_latest_state_in_the_service() => Context.NameHeldByService().ShouldEqual("Alicia");
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_the_service_still_holds_the_state<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_kept_state_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_the_service_still_holds_the_state<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_kept_state_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_the_service_still_holds_the_state<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_kept_state_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_the_service_still_holds_the_state<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : replaying_kept_state_context(fixture, true, ReadModelKind.Reducer);
}
