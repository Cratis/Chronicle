// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using Cratis.Chronicle.Jobs;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_declaring_idempotency;

/// <summary>
/// The context that registers a sink with replay stated as allowed over an upsert that is not idempotent.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class allowed_over_non_idempotent_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public string Refusal = string.Empty;

    async Task Because()
    {
        await StartService();
        await RegisterService();
        Refusal = await ReasonRegisteringIsRefused<AllowedOverNonIdempotentProjection, AllowedOverNonIdempotentState, AllowedOverNonIdempotentReducer>();
    }
}

/// <summary>
/// A replay policy can only narrow what the operations allow, so replay stated as allowed over a write that is not idempotent is refused when
/// the read model is registered, and nothing is sent to the service.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_replay_is_allowed_over_a_non_idempotent_upsert<TContext>(TContext context) : Given<TContext>(context)
    where TContext : allowed_over_non_idempotent_context
{
    [InProcessFact] public void should_refuse_the_registration() => Context.Refusal.ShouldContain("is not idempotent");
    [InProcessFact] public void should_name_the_operation() => Context.Refusal.ShouldContain($"'{customers_context.NonIdempotentOperation}'");
    [InProcessFact] public void should_say_how_to_fix_it() => Context.Refusal.ShouldContain("declare replay none");
    [InProcessFact] public void should_not_have_called_the_service() => Context.Service.Calls.ShouldBeEmpty();
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_replay_is_allowed_over_a_non_idempotent_upsert<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_non_idempotent_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_replay_is_allowed_over_a_non_idempotent_upsert<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_non_idempotent_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_replay_is_allowed_over_a_non_idempotent_upsert<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_non_idempotent_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_replay_is_allowed_over_a_non_idempotent_upsert<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_non_idempotent_context(fixture, true, ReadModelKind.Reducer);
}

/// <summary>
/// The context that stores state through an upsert that is not idempotent, without stating replay.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class derived_over_non_idempotent_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public bool Replayable = true;
    public JobId ReplayJob = new(Guid.NewGuid());
    public int UpsertsBeforeReplay;
    public int UpsertsAfterReplay;

    async Task Because()
    {
        await StartService();
        await RegisterService();
        await RegisterReadModel<DerivedOverNonIdempotentProjection, DerivedOverNonIdempotentState, DerivedOverNonIdempotentReducer>();
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(NonIdempotentUpsertRecorded, 1);
        Replayable = await IsObserverReplayable();
        UpsertsBeforeReplay = Service.Calls.Count(_ => _.Operation == NonIdempotentUpsertRecorded);

        Service.LoseState();
        ReplayJob = await RequestReplay();

        // A change after the refused replay is the fact to wait for: the service then receives exactly that one write and not the earlier state again.
        var changed = await Append(new CustomerRegistered("Alice", 31));
        await WaitUntilObserved(changed);
        await Service.WaitForCalls(NonIdempotentUpsertRecorded, UpsertsBeforeReplay + 1);
        UpsertsAfterReplay = Service.Calls.Count(_ => _.Operation == NonIdempotentUpsertRecorded);
    }
}

/// <summary>
/// Without a stated replay policy, replay is derived from the operations: a write that is not idempotent makes the observer non-replayable.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_replay_is_not_stated_over_a_non_idempotent_upsert<TContext>(TContext context) : Given<TContext>(context)
    where TContext : derived_over_non_idempotent_context
{
    [InProcessFact] public void should_have_written_the_state() => Context.UpsertsBeforeReplay.ShouldEqual(1);
    [InProcessFact] public void should_make_the_observer_non_replayable() => Context.Replayable.ShouldBeFalse();
    [InProcessFact] public void should_refuse_the_replay_by_starting_no_job() => Context.ReplayJob.ShouldEqual(JobId.NotSet);
    [InProcessFact] public void should_send_only_the_later_change_and_not_the_state_again() => Context.UpsertsAfterReplay.ShouldEqual(Context.UpsertsBeforeReplay + 1);
}

[Collection(ChronicleCollection.Name)]
public class and_replay_is_derived_for_a_projection_in_an_http_service(and_replay_is_derived_for_a_projection_in_an_http_service.context context) : and_replay_is_not_stated_over_a_non_idempotent_upsert<and_replay_is_derived_for_a_projection_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : derived_over_non_idempotent_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_replay_is_derived_for_a_reducer_in_an_http_service(and_replay_is_derived_for_a_reducer_in_an_http_service.context context) : and_replay_is_not_stated_over_a_non_idempotent_upsert<and_replay_is_derived_for_a_reducer_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : derived_over_non_idempotent_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_replay_is_derived_for_a_projection_in_a_grpc_service(and_replay_is_derived_for_a_projection_in_a_grpc_service.context context) : and_replay_is_not_stated_over_a_non_idempotent_upsert<and_replay_is_derived_for_a_projection_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : derived_over_non_idempotent_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_replay_is_derived_for_a_reducer_in_a_grpc_service(and_replay_is_derived_for_a_reducer_in_a_grpc_service.context context) : and_replay_is_not_stated_over_a_non_idempotent_upsert<and_replay_is_derived_for_a_reducer_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : derived_over_non_idempotent_context(fixture, true, ReadModelKind.Reducer);
}

/// <summary>
/// The context that stores state through an upsert declared idempotent, with replay stated as allowed, and replays it into a service that lost its data.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class allowed_over_idempotent_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public bool Replayable;
    public string?[] KeysBeforeReplay = [];
    public string?[] KeysSentByReplay = [];

    string RecordedUpsert => NonIdempotentUpsertRecorded;

    async Task Because()
    {
        await StartService();
        await RegisterService();
        await RegisterReadModel<AllowedOverIdempotentProjection, AllowedOverIdempotentState, AllowedOverIdempotentReducer>();
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(RecordedUpsert, 1);
        KeysBeforeReplay = [.. Service.Calls.Where(_ => _.Operation == RecordedUpsert).Select(_ => _.IdempotencyKey)];
        Replayable = await IsObserverReplayable();

        Service.LoseState();
        await Replay();
        await Service.WaitForCalls(RecordedUpsert, KeysBeforeReplay.Length + 1);
        KeysSentByReplay = [.. Service.Calls.Where(_ => _.Operation == RecordedUpsert).Skip(KeysBeforeReplay.Length).Select(_ => _.IdempotencyKey)];
    }
}

/// <summary>
/// An upsert declared idempotent lets replay go through it, even though a POST is not idempotent by its verb.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_upsert_is_declared_idempotent<TContext>(TContext context) : Given<TContext>(context)
    where TContext : allowed_over_idempotent_context
{
    [InProcessFact] public void should_leave_the_observer_replayable() => Context.Replayable.ShouldBeTrue();
    [InProcessFact] public void should_send_the_state_again() => Context.KeysSentByReplay.ShouldNotBeEmpty();
    [InProcessFact] public void should_send_it_with_the_idempotency_keys_it_was_first_sent_with() => Context.KeysSentByReplay.All(_ => Context.KeysBeforeReplay.Contains(_)).ShouldBeTrue();
    [InProcessFact] public void should_hold_the_state_in_the_service_again() => Context.NameHeldByService().ShouldEqual("Alice");
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_replayed_through_an_http_post(and_a_projection_is_replayed_through_an_http_post.context context) : and_the_upsert_is_declared_idempotent<and_a_projection_is_replayed_through_an_http_post.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_idempotent_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_replayed_through_an_http_post(and_a_reducer_is_replayed_through_an_http_post.context context) : and_the_upsert_is_declared_idempotent<and_a_reducer_is_replayed_through_an_http_post.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_idempotent_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_replayed_through_a_grpc_method_declared_idempotent(and_a_projection_is_replayed_through_a_grpc_method_declared_idempotent.context context) : and_the_upsert_is_declared_idempotent<and_a_projection_is_replayed_through_a_grpc_method_declared_idempotent.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_idempotent_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_replayed_through_a_grpc_method_declared_idempotent(and_a_reducer_is_replayed_through_a_grpc_method_declared_idempotent.context context) : and_the_upsert_is_declared_idempotent<and_a_reducer_is_replayed_through_a_grpc_method_declared_idempotent.context>(context)
{
    public class context(ChronicleFixture fixture) : allowed_over_idempotent_context(fixture, true, ReadModelKind.Reducer);
}
