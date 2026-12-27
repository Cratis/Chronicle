// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

[PerFactSpecificationLifecycle]
public class and_an_ordinary_failed_partition_retry_is_refused : given.a_performing_job_step
{
    [Theory]
    [InlineData(ObserverType.Projection)]
    [InlineData(ObserverType.Reducer)]
    public async Task should_park_at_the_refused_event_without_changing_delivery_origin(ObserverType observerType)
    {
        var arguments = await PrepareRecovery(observerType);
        await _jobStep.Prepare(arguments);
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(10UL)]);
        var answer = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Refused") with { RefusedRetry = (10UL, 12UL) };
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(answer);

        await _jobStep.InvokePerformStep(await _jobStep.GetState());

        await _observerSubscriber.Received(1).OnNext(
            arguments.Partition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Is<ObserverSubscriberContext>(context => context.Origin == ObservationOrigin.CatchUp));
        await _observer.Received(1).PartitionFailed(
            arguments.Partition, (EventSequenceNumber)10UL, Arg.Is<IEnumerable<string>>(messages => messages.SequenceEqual(new[] { ObserverSubscriberResult.RefusedRetryReason })),
            Arg.Any<string>(), FailureKind.Handling, null, null, WebhookDeliveryFailurePolicy.ParkPartition);
    }

    async Task<HandleEventsForPartitionArguments> PrepareRecovery(ObserverType observerType)
    {
        var jobTypes = Substitute.For<IJobTypes>();
        jobTypes.GetFor(Arg.Any<Type>()).Returns(Result<JobType, IJobTypes.GetForError>.Success(new JobType("RetryFailedPartition")));
        var storage = Substitute.For<IJobsStorage>();
        var key = _performState.ObserverKey;
        storage.GetFor(key.EventStore.Value, key.Namespace.Value).Returns(new JobsStorage(Substitute.For<IJobStorage>(), Substitute.For<IJobStepStorage>()));
        _silo.AddService(jobTypes);
        _silo.AddService(storage);
        _silo.AddService(new JsonSerializerOptions());
        var job = await _silo.CreateGrainAsync<TestableRetryFailedPartition>(JobId.New(), new JobKey(key.EventStore.Value, key.Namespace.Value));
        var steps = await job.PrepareRecoverySteps(new(key, observerType, _performState.Partition, 10UL, []));
        return (HandleEventsForPartitionArguments)steps[0].Request;
    }
}
