// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_the_grain_inventory_hangs_during_removal : given.a_removal
{
    static readonly EventStoreName _eventStore = "store";
    readonly Channel<bool> _inventoryRequested = Channel.CreateUnbounded<bool>();
    IEventStoreStorage _eventStoreStorage;

    void Establish()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        var management = Substitute.For<IManagementGrain>();
        grainFactory.GetGrain<IManagementGrain>(0).Returns(management);
        management.GetDetailedGrainStatistics().Returns(_ =>
        {
            _inventoryRequested.Writer.TryWrite(true);
            return new TaskCompletionSource<DetailedGrainStatistic[]>().Task;
        });

        var storage = Substitute.For<IStorage>();
        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _eventStoreStorage.DropNamespaceForIncarnation(Arg.Any<NamespaceLifecycle>())
            .Returns(call => _eventStoreStorage.DropNamespace(call.Arg<NamespaceLifecycle>().Namespace));
        storage.GetEventStore(_eventStore).Returns(_eventStoreStorage);

        // Every silo has forgotten the namespace, so Deactivate goes on to take the inventory.
        var cacheRelease = Substitute.For<INamespaceCacheRelease>();
        cacheRelease.TryForgetEverywhere(_eventStore, _name, Arg.Any<TimeSpan>()).Returns(true);

        var deactivation = new NamespaceGrainDeactivation(grainFactory, NullLogger<NamespaceGrainDeactivation>.Instance, _clock);
        var remover = new NamespaceRemover(
            grainFactory,
            storage,
            Substitute.For<IReminderTable>(),
            NullLogger<NamespaceRemover>.Instance,
            NamespaceCasingContext.Create(),
            deactivation,
            cacheRelease,
            clock: _clock);

        _execute = state => state.Stage is NamespaceRemovalStage.Deactivate or NamespaceRemovalStage.Drop or NamespaceRemovalStage.VerifyDropped or NamespaceRemovalStage.DeleteListing
            ? remover.ExecuteForIncarnation(_eventStore, state)
            : Task.CompletedTask;
    }

    async Task Because()
    {
        var running = _recovery.Tick(_name);

        // Deactivate takes an inventory that never answers, within half of the attempt time left.
        await _inventoryRequested.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _clock.Advance(TimeSpan.FromSeconds(15));

        await running.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] async Task should_not_drop_the_namespace() => await _eventStoreStorage.DidNotReceive().DropNamespace(_name);
    [Fact] void should_fail_the_attempt_for_a_later_retry() => _state.AttemptInProgress.ShouldBeFalse();
    [Fact] void should_keep_the_removal_going() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Closing);
}
