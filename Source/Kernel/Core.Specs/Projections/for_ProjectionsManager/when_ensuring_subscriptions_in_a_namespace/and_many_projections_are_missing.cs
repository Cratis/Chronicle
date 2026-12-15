// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_ensuring_subscriptions_in_a_namespace;

public class and_many_projections_are_missing : given.a_projections_manager_grain
{
    static readonly int _limit = Math.Clamp(Environment.ProcessorCount * 2, 4, 16);
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    readonly TaskScheduler _activationScheduler = new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler;
    readonly TaskCompletionSource<bool> _releaseProbes = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _setupsStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseSetups = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConcurrentQueue<ProjectionId> _setUp = [];
    ProjectionDefinition[] _definitions;
    int _probesBeforeRelease;
    int _setupsStartedCount;
    int _setupsBeforeRelease;
    int _callsOffScheduler;

    async Task Establish()
    {
        await _silo.TimerRegistry.FireAllAsync();
        _definitions = Enumerable.Range(0, _limit + 1)
            .Select(index => CreateDefinition($"projection-{index}", "the-read-model"))
            .ToArray();
        _state.Projections = _definitions;
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _observerGrain.IsSubscriptionEstablished().Returns(_ =>
        {
            RecordScheduler();
            if (!_releaseProbes.Task.IsCompleted) Interlocked.Increment(ref _probesBeforeRelease);
            return _releaseSetups.Task.IsCompleted ? Task.FromResult(true) : _releaseProbes.Task;
        });
        _projectionGrain.SetDefinition(Arg.Any<ProjectionDefinition>()).Returns(call =>
        {
            RecordScheduler();
            _setUp.Enqueue(call.Arg<ProjectionDefinition>().Identifier);
            if (Interlocked.Increment(ref _setupsStartedCount) == _limit) _setupsStarted.TrySetResult();
            return _releaseSetups.Task;
        });
    }

    Task Because() => Task.Factory.StartNew(EnsureSubscriptions, CancellationToken.None, TaskCreationOptions.None, _activationScheduler).Unwrap();

    async Task EnsureSubscriptions()
    {
        var pass = _grain.EnsureSubscribedIn(EventStoreNamespaceName.Default);
        try
        {
            // The probe calls start before the pass first yields. Setups start only after all probes finish.
            _releaseProbes.SetResult(false);
            await _setupsStarted.Task.WaitAsync(_timeout, TimeProvider.System);
            _setupsBeforeRelease = _setUp.Count;
        }
        finally
        {
            _releaseSetups.TrySetResult();
            await pass.WaitAsync(_timeout, TimeProvider.System);
        }
    }

    void RecordScheduler()
    {
        if (TaskScheduler.Current != _activationScheduler) Interlocked.Increment(ref _callsOffScheduler);
    }

    [Fact] void should_bound_probes_before_subscribing() => _probesBeforeRelease.ShouldEqual(_limit);
    [Fact] void should_bound_definition_setup_before_admission() => _setupsBeforeRelease.ShouldEqual(_limit);
    [Fact] void should_set_up_every_missing_projection() => _setUp.ShouldContainOnly(_definitions.Select(definition => definition.Identifier));
    [Fact] void should_keep_the_rpc_calls_on_the_activation_scheduler() => _callsOffScheduler.ShouldEqual(0);
}
