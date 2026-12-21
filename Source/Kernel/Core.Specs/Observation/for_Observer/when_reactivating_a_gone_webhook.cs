// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.Alerts;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition;
using Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute.Extensions;
using Orleans.TestKit;
using Orleans.Utilities;
using WebhookManager = Cratis.Chronicle.Observation.Webhooks.Webhooks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_reactivating_a_gone_webhook : given.a_webhook_observer
{
    static readonly ReplayEpoch _replay = new(Guid.NewGuid());
    static readonly WebhookRetirement _fault = new("https://receiver.example", DateTimeOffset.UnixEpoch);
    readonly TestKitSilo _managerSilo = new();
    readonly TestKitSilo _jobSilo = new();
    readonly TestKitSilo _stepSilo = new();
    readonly List<EventSequenceNumber> _delivered = [];
    IReadOnlyCollection<OpenIncident> _openIncidents = [];
    IPersistentState<HandleEventsForPartitionState> _stepState;
    RetryFailedPartitionRequest _retry;
    bool _raisedBeforeRegistration;

    void Establish()
    {
        var options = Substitute.For<IOptionsMonitor<ChronicleOptions>>();
        options.CurrentValue.Returns(new ChronicleOptions());
        var evaluator = new ObserverAlertEvaluator(new AlertConditions(options, NullLogger<AlertConditions>.Instance));
        _observerAlerts.Configure().Reconcile(Arg.Any<ObserverAlertSnapshot>()).Returns(call =>
        {
            var snapshot = call.Arg<ObserverAlertSnapshot>();
            _openIncidents = evaluator.Evaluate(snapshot, _openIncidents, _fault.Occurred).ApplyTo(_openIncidents);
            return new ObserverAlertReceipt(snapshot.LifecycleId, snapshot.Revision, ObserverAlertReconciliation.Applied);
        });

        var definition = new WebhookDefinition(
            _observerId.Value,
            WebhookOwner.Client,
            _observerKey.EventSequenceId,
            ["Event1", "Event2"],
            new("https://receiver.example/hook", WebhookAuthorization.None, new Dictionary<string, string>()));
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetAll().Returns([_observerKey.Namespace]);
        var proxy = Substitute.For<IObserver>();
        proxy.GetInformation().Returns(_ => _observer.GetInformation());
        proxy.GetSubscription().Returns(_ => _observer.GetSubscription());
        proxy.CanResumeFailedPartition(Arg.Any<Key>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>())
            .Returns(call => _observer.CanResumeFailedPartition(call.ArgAt<Key>(0), call.ArgAt<FailedPartitionId?>(1), call.ArgAt<Guid?>(2)));
        proxy.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), null, true, null, true, false)
            .Returns(call => _observer.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, call.Arg<EventTypeSet>(), SiloAddress.Zero));
        _managerSilo.AddProbe(_ => namespaces);
        _managerSilo.AddProbe(_ => proxy);
        _managerSilo.AddProbe(_ => Substitute.For<IWebhook>());
        _managerSilo.AddService(Substitute.For<ILocalSiloDetails>());
        _managerSilo.AddService(NullLogger<WebhookManager>.Instance);
        _managerSilo.StorageManager.GetStorage<WebhooksState>(typeof(WebhookManager).FullName).State = new() { Webhooks = [definition] };
        ConfigureReplay(proxy);
    }

    async Task Because()
    {
        var lifecycle = _stateStorage.State.AlertLifecycleId;
        var context = new PartitionFailureContext(WebhookDeliveryFailurePolicy.ParkPartition, ReplayEpoch: _replay, ReplayUpTo: 60UL)
        {
            WebhookGone = new(lifecycle, _fault)
        };
        await _observer.PartitionFailed("partition", 42UL, ["410"], string.Empty, FailureKind.Handling, null, null, context);
        await _observer.PartitionFailed("partition", 43UL, ["410"], string.Empty, FailureKind.Handling, null, null, context with
        {
            WebhookGone = new(lifecycle, _fault with { Occurred = _fault.Occurred.AddSeconds(1) })
        });
        await ReportAlerts();
        _raisedBeforeRegistration = _openIncidents.Any(incident => incident.Condition == AlertConditionKind.WebhookReceiverGone);

        var manager = await _managerSilo.CreateGrainAsync<WebhookManager>(_observerKey.EventStore.Value);
        var factory = Substitute.For<IGrainFactory>();
        factory.GetGrain<IWebhooks>(_observerKey.EventStore.Value).Returns(manager);
        var reactor = new WebhookReactor(factory, NullLogger<WebhookReactor>.Instance);
        await reactor.Reregistered(new(), EventContext.EmptyWithEventSourceId(_observerId.Value) with { EventStore = _observerKey.EventStore });
        await ReportAlerts();
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();

        var job = await _jobSilo.CreateGrainAsync<TestableRetryFailedPartition>(
            JobId.New(),
            new JobKey(_observerKey.EventStore, _observerKey.Namespace));
        var arguments = (HandleEventsForPartitionArguments)(await job.PrepareRecoverySteps(_retry)).Single().Request;
        var step = await _stepSilo.CreateGrainAsync<TestableHandleEventsForPartition>(
            JobStepId.New(),
            new JobStepKey(JobId.New(), _observerKey.EventStore, _observerKey.Namespace));
        await step.Prepare(arguments);
        await step.InvokePerformStep(_stepState.State);
    }

    [Fact] void should_preserve_the_first_undelivered_event_and_replay_boundary()
    {
        var checkpoint = _failedPartitionsState.Partitions.Single();
        checkpoint.EffectiveRecoveryCursor.Position.ShouldEqual((EventSequenceNumber)42UL);
        checkpoint.ReplayEpoch.ShouldEqual(_replay);
        checkpoint.ReplayUpTo.ShouldEqual((EventSequenceNumber)60UL);
        checkpoint.Attempts.Count().ShouldEqual(1);
    }

    [Fact] void should_resume_delivery_at_the_unacknowledged_event_up_to_the_replay_boundary() =>
        _delivered.ShouldEqual([(EventSequenceNumber)42UL, (EventSequenceNumber)60UL]);

    [Fact] void should_clear_the_gone_incident_when_the_unchanged_registration_is_applied()
    {
        _raisedBeforeRegistration.ShouldBeTrue();
        _stateStorage.State.WebhookRetirement.ShouldBeNull();
        _openIncidents.ShouldNotContain(incident => incident.Condition == AlertConditionKind.WebhookReceiverGone);
    }

    void ConfigureReplay(IObserver proxy)
    {
        _jobsManager.When(jobs => jobs.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>()))
            .Do(call => _retry = call.Arg<RetryFailedPartitionRequest>());
        _eventSequenceStorage.GetRange(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId>(),
            Arg.Any<IEnumerable<EventType>>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>()).Returns(call =>
        {
            var cursor = Substitute.For<IEventCursor>();
            var positions = new EventSequenceNumber[] { 41UL, 42UL, 60UL, 61UL };
            cursor.Current.Returns(positions.Where(position => position >= call.ArgAt<EventSequenceNumber>(0) && position <= call.ArgAt<EventSequenceNumber>(1))
                .Select(AppendedEvent.EmptyWithEventSequenceNumber).ToArray());
            cursor.MoveNext().Returns(true, false);
            return cursor;
        });
        var subscriber = Substitute.For<IWebhookObserverSubscriber>();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _delivered.AddRange(call.Arg<IEnumerable<AppendedEvent>>().Select(@event => @event.Context.SequenceNumber));
                return ObserverSubscriberResult.Ok(_delivered[^1]);
            });
        _stepSilo.AddProbe(_ => subscriber);
        _stepSilo.AddService(_storage);
        _stepSilo.AddService(_eventCompliance);
        _stepSilo.AddService(_eventGenerationRelease);
        _stepSilo.AddService(_observerServiceClient);
        _stepSilo.AddService(_configurationProvider);
        _stepSilo.AddService(Substitute.For<IJobStepThrottle>());
        _stepSilo.AddService<IObserverSubscriberSelector>(new RoundRobinObserverSubscriberSelector());
        _stepSilo.AddService<ILoggerFactory>(NullLoggerFactory.Instance);
        _stepSilo.AddService(NullLogger<HandleEventsForPartition>.Instance);
        _stepSilo.AddProbe(_ => proxy);
        _stepSilo.AddService<TimeProvider>(TimeProvider.System);

        _jobSilo.AddProbe(_ => proxy);
        _jobSilo.AddService(_storage);
        _jobSilo.AddService<ILoggerFactory>(NullLoggerFactory.Instance);
        _jobSilo.AddService(new JsonSerializerOptions());
        _jobSilo.AddService(NullLogger<IJob>.Instance);
        _jobSilo.AddService(NullLogger<ObserverManager<IJobObserver>>.Instance);
        var jobTypes = Substitute.For<IJobTypes>();
        jobTypes.GetFor(Arg.Any<Type>()).Returns(Result<JobType, IJobTypes.GetForError>.Success(new JobType(nameof(RetryFailedPartition))));
        _jobSilo.AddService(jobTypes);
        _stepState = _stepSilo.AddPersistentStateStorage<HandleEventsForPartitionState>(nameof(JobStepState), Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps);
    }
}
