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
    static readonly TimeSpan[] _sweepBudgets = [TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(7.5)];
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
        storage.GetEventStore(_eventStore).Returns(_eventStoreStorage);

        var deactivation = new NamespaceGrainDeactivation(grainFactory, NullLogger<NamespaceGrainDeactivation>.Instance, _clock);
        var remover = new NamespaceRemover(
            grainFactory,
            storage,
            Substitute.For<IReminderTable>(),
            NullLogger<NamespaceRemover>.Instance,
            NamespaceCasingContext.Create(),
            deactivation,
            clock: _clock);

        _execute = state => state.Stage is NamespaceRemovalStage.Drop or NamespaceRemovalStage.DeleteListing
            ? remover.ExecuteForIncarnation(_eventStore, state)
            : Task.CompletedTask;
    }

    async Task Because()
    {
        var running = _recovery.Tick(_name);

        // Drop and DeleteListing each release grains through an inventory that never answers. Each sweep may use half of
        // the attempt time left, so advance past each sweep budget in turn.
        foreach (var budget in _sweepBudgets)
        {
            await _inventoryRequested.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            _clock.Advance(budget);
        }

        await running.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_finish_removed() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
    [Fact] async Task should_drop_the_namespace() => await _eventStoreStorage.Received(1).DropNamespace(_name);
}
