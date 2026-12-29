// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using Cratis.Chronicle.Jobs;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_replay_is_not_allowed;

/// <summary>
/// The context that stores state in a service that cannot take the writes again.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class non_replayable_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : customers_context(fixture, grpc, kind)
{
    public bool Replayable = true;
    public JobId ReplayJob = new(Guid.NewGuid());
    public int UpsertsBeforeReplay;
    public int UpsertsAfterReplay;

    async Task Because()
    {
        await Start(replayable: false);
        var registered = await Append(new CustomerRegistered("Alice", 30));
        await WaitUntilObserved(registered);
        await Service.WaitForCalls(UpsertOperation, 1);
        Replayable = await IsObserverReplayable();
        UpsertsBeforeReplay = Service.Calls.Count(_ => _.Operation == UpsertOperation);

        Service.LoseState();
        ReplayJob = await RequestReplay();

        // A change after the refused replay is the fact to wait for: the service then receives exactly that one write and not the earlier state again.
        var changed = await Append(new CustomerRegistered("Alice", 31));
        await WaitUntilObserved(changed);
        await Service.WaitForCalls(UpsertOperation, UpsertsBeforeReplay + 1);
        UpsertsAfterReplay = Service.Calls.Count(_ => _.Operation == UpsertOperation);
    }
}

/// <summary>
/// State that cannot be written again makes the observer non-replayable, and a request to replay it is refused.
/// </summary>
/// <typeparam name="TContext">The type of the scenario context.</typeparam>
/// <param name="context">The scenario context.</param>
public abstract class and_the_sink_declares_no_replay<TContext>(TContext context) : Given<TContext>(context)
    where TContext : non_replayable_context
{
    [InProcessFact] public void should_have_written_the_state() => Context.UpsertsBeforeReplay.ShouldEqual(1);
    [InProcessFact] public void should_make_the_observer_non_replayable() => Context.Replayable.ShouldBeFalse();
    [InProcessFact] public void should_refuse_the_replay_by_starting_no_job() => Context.ReplayJob.ShouldEqual(JobId.NotSet);
    [InProcessFact] public void should_send_only_the_later_change_and_not_the_state_again() => Context.UpsertsAfterReplay.ShouldEqual(Context.UpsertsBeforeReplay + 1);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_an_http_service(and_a_projection_is_stored_in_an_http_service.context context) : and_the_sink_declares_no_replay<and_a_projection_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : non_replayable_context(fixture, false, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_an_http_service(and_a_reducer_is_stored_in_an_http_service.context context) : and_the_sink_declares_no_replay<and_a_reducer_is_stored_in_an_http_service.context>(context)
{
    public class context(ChronicleFixture fixture) : non_replayable_context(fixture, false, ReadModelKind.Reducer);
}

[Collection(ChronicleCollection.Name)]
public class and_a_projection_is_stored_in_a_grpc_service(and_a_projection_is_stored_in_a_grpc_service.context context) : and_the_sink_declares_no_replay<and_a_projection_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : non_replayable_context(fixture, true, ReadModelKind.Projection);
}

[Collection(ChronicleCollection.Name)]
public class and_a_reducer_is_stored_in_a_grpc_service(and_a_reducer_is_stored_in_a_grpc_service.context context) : and_the_sink_declares_no_replay<and_a_reducer_is_stored_in_a_grpc_service.context>(context)
{
    public class context(ChronicleFixture fixture) : non_replayable_context(fixture, true, ReadModelKind.Reducer);
}
