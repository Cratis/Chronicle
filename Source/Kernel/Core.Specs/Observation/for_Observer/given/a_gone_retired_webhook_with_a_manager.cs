// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts;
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
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NSubstitute.Extensions;
using Orleans.TestKit;
using Orleans.Utilities;
using WebhookManager = Cratis.Chronicle.Observation.Webhooks.Webhooks;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_gone_retired_webhook_with_a_manager : a_webhook_observer
{
    protected static readonly ReplayEpoch _replay = new(Guid.NewGuid());
    static readonly WebhookRetirement _fault = new("https://receiver.example", DateTimeOffset.UnixEpoch);
    protected readonly TestKitSilo _managerSilo = new();
    protected static readonly EventStoreNamespaceName _otherNamespace = "other-namespace";
    protected readonly List<EventSequenceNumber> _delivered = [];
    protected readonly List<(WebhookId WebhookId, EventStoreNamespaceName Namespace, Guid LifecycleId)> _retries = [];
    protected readonly IObserver _otherObserver = Substitute.For<IObserver>();
    protected INamespaces _managerNamespaces;
    protected int _deliveredRetries;
    protected IWebhooks _observedManager;
    readonly TestKitSilo _jobSilo = new();
    readonly TestKitSilo _stepSilo = new();
    protected IReadOnlyCollection<OpenIncident> _openIncidents = [];
    protected WebhookManager _manager;
    protected WebhookDefinition _definition;
    protected string _reminderName;
    protected bool _validationUnavailable;
    protected bool _validationPermanentlyRejected;
    protected int _validations;
    TaskCompletionSource? _validationHold;
    Task? _heldTurn;
    IPersistentState<HandleEventsForPartitionState> _stepState;
    RetryFailedPartitionRequest _retry;

    async Task Establish()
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

        _definition = new WebhookDefinition(
            _observerId.Value,
            WebhookOwner.Client,
            _observerKey.EventSequenceId,
            ["Event1", "Event2"],
            new("https://receiver.example/hook", WebhookAuthorization.None, new Dictionary<string, string>()));
        _eventStoreStorage.Webhooks.Get(Arg.Any<WebhookId>()).Returns(_definition);
        _managerNamespaces = Substitute.For<INamespaces>();
        _managerNamespaces.GetAll().Returns([_observerKey.Namespace]);
        var webhookGrain = Substitute.For<IWebhook>();
        webhookGrain.GetDefinition().Returns(_definition);

        // The observer only records what it asks of the manager; each spec decides whether a request arrives.
        _observedManager = Substitute.For<IWebhooks>();
        _observedManager.When(manager => manager.RetryReactivation(Arg.Any<WebhookId>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<Guid>()))
            .Do(call => _retries.Add((call.Arg<WebhookId>(), call.Arg<EventStoreNamespaceName>(), call.Arg<Guid>())));
        _silo.AddProbe(_ => _observedManager);

        var proxy = Substitute.For<IObserver>();
        proxy.GetInformation().Returns(_ => _observer.GetInformation());
        proxy.GetSubscription().Returns(_ => _observer.GetSubscription());
        proxy.CanResumeFailedPartition(Arg.Any<Key>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>())
            .Returns(call => _observer.CanResumeFailedPartition(call.ArgAt<Key>(0), call.ArgAt<FailedPartitionId?>(1), call.ArgAt<Guid?>(2)));
        proxy.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), null, true, null, true, false)
            .Returns(call => InObserverTurn(() => _observer.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, call.Arg<EventTypeSet>(), SiloAddress.Zero)));
        proxy.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), null, true, null, false, true)
            .Returns(call => InObserverTurn(() => _observer.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, call.Arg<EventTypeSet>(), SiloAddress.Zero, reactivateRetired: false, automatic: true)));
        proxy.NeedsSubscriptionRecovery(Arg.Any<EventTypeSet>()).Returns(call => _observer.NeedsSubscriptionRecovery(call.Arg<EventTypeSet>()));
        _managerSilo.AddProbe(_ => _managerNamespaces);
        _managerSilo.AddProbe(key => key.ToString().Contains(_otherNamespace.Value) ? _otherObserver : proxy);
        _managerSilo.AddProbe(_ => webhookGrain);
        _managerSilo.AddService(Substitute.For<ILocalSiloDetails>());
        _managerSilo.AddService(NullLogger<WebhookManager>.Instance);
        _managerSilo.AddService(_webhookTargetPolicy);
        _managerSilo.StorageManager.GetStorage<WebhooksState>(typeof(WebhookManager).FullName).State = new() { Webhooks = [_definition] };
        _webhookTargetPolicy.EvaluateForDelivery(Arg.Any<string>(), Arg.Any<EventStoreName?>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValidateTarget());
        ConfigureReplay(proxy);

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
        _reminderName = $"webhook-reactivate:{_stateStorage.State.AlertLifecycleId:N}";
    }

    protected async Task Reregister()
    {
        await ActivateManager();
        var factory = Substitute.For<IGrainFactory>();
        factory.GetGrain<IWebhooks>(_observerKey.EventStore.Value).Returns(_manager);
        var reactor = new WebhookReactor(factory, NullLogger<WebhookReactor>.Instance);
        await reactor.Reregistered(new(), EventContext.EmptyWithEventSourceId(_observerId.Value) with { EventStore = _observerKey.EventStore });
    }

    protected Task TickReactivation(TimeSpan period) =>
        _observer.ReceiveReminder(_reminderName, new TickStatus(DateTime.UtcNow, period, DateTime.UtcNow));

    protected async Task TickAndDeliverRetry(TimeSpan period)
    {
        await TickReactivation(period);
        await DeliverRetries();
    }

    protected async Task DeliverRetries()
    {
        await ActivateManager();
        foreach (var (webhookId, namespaceName, lifecycleId) in _retries.Skip(_deliveredRetries).ToArray())
        {
            _deliveredRetries++;
            await _manager.RetryReactivation(webhookId, namespaceName, lifecycleId);
        }
    }

    protected async Task ActivateManager() =>
        _manager ??= await _managerSilo.CreateGrainAsync<WebhookManager>(_observerKey.EventStore.Value);

    protected void ShouldSchedule(TimeSpan delay) =>
        _silo.ReminderRegistry.Mock.Verify(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), _reminderName, delay, delay), Times.Once);

    protected void ShouldKeepReactivationReminder() =>
        _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), It.Is<IGrainReminder>(reminder => reminder.ReminderName == _reminderName)), Times.Never);

    protected void ShouldRemoveReactivationReminder() =>
        _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), It.Is<IGrainReminder>(reminder => reminder.ReminderName == _reminderName)), Times.Once);

    /// <summary>
    /// Ticks the manager's subscription reminder, which only happens when the manager has registered it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task TickSubscription()
    {
        if (await GetSubscriptionReminder() is not { } reminder) return;

        await _manager.ReceiveReminder(reminder.ReminderName, new TickStatus(DateTime.UtcNow, TimeSpan.FromMinutes(1), DateTime.UtcNow));
    }

    protected Task<IGrainReminder?> GetSubscriptionReminder() =>
        _managerSilo.ReminderRegistry.GetReminder(default, $"webhook-subscribe:{_definition.Identifier}");

    /// <summary>
    /// Holds the next Subscribe in target validation, before it clears the retirement. Its caller times out meanwhile,
    /// as does every other caller that has to wait for the observer's turn. Reads that interleave still answer.
    /// </summary>
    protected void HoldNextSubscribe() => _validationHold = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected async Task ReleaseHeldSubscribe()
    {
        _validationHold!.SetResult();
        _validationHold = null;
        await _heldTurn!;
    }

    protected async Task DeliverParkedEvents()
    {
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();

        // An observer that is not subscribed asks for no retry, so there is nothing to deliver.
        if (_retry is null) return;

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

    async Task<WebhookTargetValidation> ValidateTarget()
    {
        _validations++;
        if (_validationHold is { } hold) await hold.Task;

        return (_validationPermanentlyRejected, _validationUnavailable) switch
        {
            (true, _) => new WebhookTargetValidation(false, "denied"),
            (_, true) => new WebhookTargetValidation(false, "temporarily unavailable") { IsIndeterminate = true },
            _ => WebhookTargetValidation.Allowed
        };
    }

    Task InObserverTurn(Func<Task> call)
    {
        if (_heldTurn is { IsCompleted: false }) return Task.FromException(new TimeoutException());

        var turn = call();
        if (_validationHold is null) return turn;

        _heldTurn = turn;
        return Task.FromException(new TimeoutException());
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
