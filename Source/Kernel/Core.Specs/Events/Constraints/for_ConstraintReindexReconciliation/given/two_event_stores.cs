// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.InMemory.Events.Constraints;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciliation.given;

public class two_event_stores : Specification
{
    protected const string First = "first-store";
    protected const string Second = "second-store";

    protected IStorage _storage;
    protected IEventStoreStorage _firstStorage;
    protected IGrainFactory _grainFactory;
    protected IConstraintReindexReconciler _reconciler;
    protected IClusterReleases _releases;
    protected ConstraintReindexReconciliation _reconciliation;

    readonly ConstraintReindexObligationStorage _secondObligations = new();

    protected virtual TimeProvider Time => TimeProvider.System;

    void Establish()
    {
        _storage = Substitute.For<IStorage>();
        _storage.GetEventStores().Returns([First, Second]);
        _firstStorage = Substitute.For<IEventStoreStorage>();
        _firstStorage.ConstraintReindexObligations.Returns(new ConstraintReindexObligationStorage());
        _storage.GetEventStore(First).Returns(_firstStorage);
        var secondStorage = Substitute.For<IEventStoreStorage>();
        secondStorage.ConstraintReindexObligations.Returns(_secondObligations);
        _storage.GetEventStore(Second).Returns(secondStorage);

        _reconciler = Substitute.For<IConstraintReindexReconciler>();
        _grainFactory = Substitute.For<IGrainFactory>();
        _grainFactory.GetGrain<IConstraintReindexReconciler>(Second).Returns(_reconciler);
        _grainFactory.ClearReceivedCalls();
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ConstraintReindexObligations, 2)], 0, 0));
        _reconciliation = new(_storage, _grainFactory, NullLogger<ConstraintReindexReconciliation>.Instance, _releases, Time);
    }

    void Destroy() => _reconciliation.Dispose();

    protected Task SecondStoreOwesARebuild() => _secondObligations.Save(new(Guid.NewGuid(), ["UniqueEmail"], [], [], DateTimeOffset.UnixEpoch));
}
