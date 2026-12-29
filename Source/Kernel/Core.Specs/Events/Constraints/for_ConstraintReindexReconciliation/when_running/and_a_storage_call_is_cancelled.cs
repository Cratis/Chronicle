// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciliation.when_running;

/// <summary>
/// Storage can cancel a call by itself, for example when it times out. The silo is not stopping then.
/// </summary>
public class and_a_storage_call_is_cancelled : given.two_event_stores
{
    readonly TaskCompletionSource _reconciled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ILifecycleObserver _lifecycleObserver;
    bool _sweptAgain;

    protected override TimeProvider Time { get; } = new given.HurriedTime();

    async Task Establish()
    {
        await SecondStoreOwesARebuild();
        _storage.GetEventStores().Returns(
            Task.FromException<IEnumerable<EventStoreName>>(new OperationCanceledException()),
            Task.FromResult<IEnumerable<EventStoreName>>([Second]));
        _reconciler.Reconcile().Returns(_ =>
        {
            _reconciled.TrySetResult();
            return Task.CompletedTask;
        });

        var lifecycle = Substitute.For<ISiloLifecycle>();
        lifecycle.Subscribe(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<ILifecycleObserver>())
            .Returns(call =>
            {
                _lifecycleObserver = call.ArgAt<ILifecycleObserver>(2);
                return Substitute.For<IDisposable>();
            });
        _reconciliation.Participate(lifecycle);
    }

    async Task Because()
    {
        await _lifecycleObserver.OnStart(CancellationToken.None);
        try
        {
            await _reconciled.Task.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
            _sweptAgain = true;
        }
        finally
        {
            await _lifecycleObserver.OnStop(CancellationToken.None);
        }
    }

    [Fact] void should_reconcile_on_a_later_sweep() => _sweptAgain.ShouldBeTrue();
}
