// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;
using Orleans.Core.Internal;
using Native = Cratis.Chronicle.Concepts;
using NativeNamespaces = KernelCore::Cratis.Chronicle.Namespaces.INamespaces;
using NativeSequence = KernelCore::Cratis.Chronicle.EventSequences.IEventSequence;

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing.given;

public abstract class a_listed_legacy_snapshot(ListedLegacySnapshotFixture fixture) : a_named_namespace(fixture)
{
    const string SavingTenant = "legacy-saving";
    const string RemovingTenant = "legacy-removing";
    static readonly TimeSpan _gateTimeout = TimeSpan.FromSeconds(20);
    readonly TaskCompletionSource _listingRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _dispatch = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _pauseListingRead;

    protected override bool StartWithBoundWriter => false;
    protected override async Task FilterOutgoingGrainCall(IOutgoingGrainCallContext call)
    {
        // Removal deactivates the namespace's grains before dropping its data and waits for them, so the paused
        // snapshot is dispatched then: the marker is closed and the namespace forgotten by that point.
        if (call.InterfaceMethod.DeclaringType == typeof(IGrainManagementExtension) && call.MethodName == nameof(IGrainManagementExtension.DeactivateOnIdle))
        {
            _dispatch.TrySetResult();
        }

        await call.Invoke();
        if (call.InterfaceMethod.DeclaringType != typeof(NativeNamespaces) || call.MethodName != nameof(NativeNamespaces.GetCanonical) ||
            call.Result is not Native.EventStoreNamespaceName { Value: RemovingTenant } || Interlocked.Exchange(ref _pauseListingRead, 0) != 1) return;
        _listingRead.SetResult();
        await _dispatch.Task.WaitAsync(_gateTimeout);
    }

    public async Task OpenAndSave()
    {
        var (listing, storage, grain) = await SeedLegacy(SavingTenant);
        await storage.SaveState(new EventSequenceState { MutationEpoch = Native.EventSequences.EventSequenceMutationEpoch.Initial.Begin() });
        await grain.GetNextSequenceNumber();

        var opened = await _capability.NamespaceLifecycles.Get(SavingTenant);
        opened!.Status.ShouldEqual(NamespaceLifecycleStatus.Open);
        opened.PreviousIncarnation.ShouldBeNull();
        var marker = await _capability.GetNamespaceMarker(SavingTenant).Get();
        marker.ShouldEqual(new NamespaceMarker(opened.Incarnation, true, 1L));
        (await storage.GetState()).MutationEpoch.Value.ShouldEqual(2UL);
        (await EventStoreStorage.Namespaces.GetAll()).Single(_ => _.Name == listing.Name).ShouldEqual(listing);
        (await NamespaceNotifications(SavingTenant)).ShouldEqual(0UL);
    }

    public async Task RemoveBeforeDispatch()
    {
        var (_, _, grain) = await SeedLegacy(RemovingTenant);
        await grain.GetNextSequenceNumber();
        Interlocked.Exchange(ref _pauseListingRead, 1);
        var snapshot = Catch.Exception(() => grain.Redact(Native.Events.EventSequenceNumber.First, Native.Events.RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));
        NamespaceLifecycle? removed;
        NamespaceMarker? marker;
        ulong notifications;
        try
        {
            await _listingRead.Task.WaitAsync(_gateTimeout);
            await _owners.Remove(_storeName, RemovingTenant);
            removed = await _capability.NamespaceLifecycles.Get(RemovingTenant);
            marker = await _capability.GetNamespaceMarker(RemovingTenant).Get();
            notifications = await NamespaceNotifications(RemovingTenant);
        }
        finally
        {
            _dispatch.TrySetResult();
        }

        var refused = Assert.IsType<NamespaceCommitRejected>(await snapshot);
        refused.Reason.ShouldEqual(NamespaceCommitRejectionReason.IncarnationMismatch);
        removed!.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
        (await _capability.NamespaceLifecycles.Get(RemovingTenant)).ShouldEqual(removed);
        (await _capability.GetNamespaceMarker(RemovingTenant).Get()).ShouldEqual(marker);
        (marker is null || !marker.IsOpen).ShouldBeTrue();
        (await EventStoreStorage.Namespaces.GetAll()).Any(_ => _.Name.Value == RemovingTenant).ShouldBeFalse();
        (await NamespaceNotifications(RemovingTenant)).ShouldEqual(notifications);

        // Removal releases the namespace's storage handles, so read through a freshly resolved one.
        var current = EventStoreStorage.GetNamespace(RemovingTenant).GetEventSequence(Native.EventSequences.EventSequenceId.Log);
        (await current.GetState()).MutationEpoch.ShouldEqual(Native.EventSequences.EventSequenceMutationEpoch.Initial);
    }

    IEventStoreStorage EventStoreStorage => Services.GetRequiredService<IStorage>().GetEventStore(_storeName);

    async Task<(NamespaceState Listing, IEventSequenceStorage Storage, NativeSequence Grain)> SeedLegacy(string tenant)
    {
        if (UseSqlite) Assert.IsType<Cratis.Chronicle.Storage.Sql.EventStores.EventStoreStorage>(EventStoreStorage);
        else Assert.IsType<Cratis.Chronicle.Storage.MongoDB.EventStoreStorage>(EventStoreStorage);
        await EventStoreStorage.Namespaces.Create(tenant, DateTimeOffset.UtcNow);
        (await _capability.NamespaceLifecycles.Get(tenant)).ShouldBeNull();
        var listing = (await EventStoreStorage.Namespaces.GetAll()).Single(_ => _.Name.Value == tenant);
        var key = new Native.EventSequences.EventSequenceKey(Native.EventSequences.EventSequenceId.Log, _storeName, tenant);
        return (listing, EventStoreStorage.GetNamespace(tenant).GetEventSequence(key.EventSequenceId), Services.GetRequiredService<IGrainFactory>().GetGrain<NativeSequence>(key.ToString()));
    }
}
