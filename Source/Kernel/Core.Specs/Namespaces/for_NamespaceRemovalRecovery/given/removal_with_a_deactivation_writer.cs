// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.Core.Internal;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery.given;

public class removal_with_a_deactivation_writer : a_removal
{
    static readonly EventStoreName _eventStore = "store";
    readonly TaskCompletionSource _deactivation = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected bool _writerActive;
    protected bool _dataExists = true;
    protected int _drops;
    protected bool _recreateOnFirstDrop;
    protected int _dropsBeforeFlush;
    protected bool _deactivationRequested;
    protected NamespaceLifecycle _beforeFlush;

    void Establish()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        var management = Substitute.For<IManagementGrain>();
        var writerId = GrainId.Create("patternminer", """{"EventStore":"store","Namespace":"tenant"}""");
        var writer = Substitute.For<IGrainManagementExtension>();
        grainFactory.GetGrain<IManagementGrain>(0).Returns(management);
        grainFactory.GetGrain<IGrainManagementExtension>(writerId).Returns(writer);
        management.GetDetailedGrainStatistics().Returns(_ => _writerActive ? [new() { GrainId = writerId }] : Array.Empty<DetailedGrainStatistic>());
#pragma warning disable CA2012 // Configuring the substitute, not consuming the stubbed ValueTask.
        writer.DeactivateOnIdle().Returns(_ =>
        {
            _deactivationRequested = true;
            return new ValueTask(_deactivation.Task);
        });
#pragma warning restore CA2012

        var storage = Substitute.For<IStorage>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        eventStoreStorage.DropNamespaceForIncarnation(Arg.Any<NamespaceLifecycle>())
            .Returns(call => eventStoreStorage.DropNamespace(call.Arg<NamespaceLifecycle>().Namespace));
        storage.GetEventStore(_eventStore).Returns(eventStoreStorage);
        eventStoreStorage.Namespaces.Returns(Substitute.For<INamespaceStorage>());
        eventStoreStorage.NamespaceDataRemains(Arg.Is<NamespaceLifecycle>(state => state.Namespace == _name)).Returns(_ => Task.FromResult(_dataExists));
        eventStoreStorage.DropNamespace(_name).Returns(_ =>
        {
            _drops++;
            _dataExists = _recreateOnFirstDrop && _drops == 1;
            return Task.CompletedTask;
        });

        var deactivation = new NamespaceGrainDeactivation(grainFactory, NullLogger<NamespaceGrainDeactivation>.Instance, _clock);
        var cacheRelease = Substitute.For<INamespaceCacheRelease>();
        cacheRelease.TryForgetEverywhere(_eventStore, _name, Arg.Any<TimeSpan>()).Returns(true);
        var remover = new NamespaceRemover(
            grainFactory,
            storage,
            Substitute.For<IReminderTable>(),
            NullLogger<NamespaceRemover>.Instance,
            NamespaceCasingContext.Create(),
            deactivation,
            cacheRelease,
            clock: _clock);
        _recovery = new(
            _storage,
            ExecuteStage,
            _clock);

        Task<NamespaceRemovalStageOutcome> ExecuteStage(NamespaceLifecycle state)
        {
            _effects.Add(state.Stage);
            return state.Stage is NamespaceRemovalStage.CloseMarker or NamespaceRemovalStage.Forget or NamespaceRemovalStage.Cleanup
                ? Task.FromResult(NamespaceRemovalStageOutcome.Completed)
                : remover.ExecuteForIncarnation(_eventStore, state);
        }
    }

    protected async Task RemoveAcrossDeactivation()
    {
        _beforeFlush = (await _recovery.Tick(_name).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System))!;
        _dropsBeforeFlush = _drops;

        // Model a PatternMiner-like activation: it can recreate storage while flushing, and appears in inventory
        // until that write finishes. Let it finish only after the lifecycle owner has yielded its turn.
        _dataExists = true;
        _writerActive = false;
        _deactivation.SetResult();
        await _recovery.Tick(_name);
    }
}
