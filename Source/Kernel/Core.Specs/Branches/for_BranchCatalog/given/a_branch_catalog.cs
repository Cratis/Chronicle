// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.EventSequences;
using Orleans.TestKit;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.given;

public class a_branch_catalog : Specification
{
    protected static readonly DateTimeOffset _started = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    protected static readonly EventSequenceNumber _tail = 41UL;
    protected TestKitSilo _silo = new();
    protected ManualClock _clock;
    protected BranchCatalog _catalog;
    protected IBranchCatalogStorage _storage;
    protected IEventSequence _systemSequence;
    protected List<object> _appended;
    protected IBranchStorageCleanup _storageCleanup;
    protected IEventStoreStorage _eventStoreStorage;
    protected IEventStoreNamespaceStorage _branchNamespaceStorage;

    async Task Establish()
    {
        _clock = new(_started);
        _appended = [];
        _storage = new Storage.InMemory.Branches.BranchCatalogStorage();

        var storage = Substitute.For<IStorage>();
        var eventStoreStorage = _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _branchNamespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        var eventLog = Substitute.For<IEventSequenceStorage>();
        storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStoreStorage);
        storage.GetEventStoreWithoutProvisioning(Arg.Any<EventStoreName>()).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(call => BranchScope.IsScoped(call.Arg<EventStoreNamespaceName>()) ? _branchNamespaceStorage : namespaceStorage);
        namespaceStorage.Branches.Returns(_storage);
        namespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(eventLog);
        _branchNamespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(eventLog);
        eventLog.GetTailSequenceNumber().Returns(_tail);

        _systemSequence = Substitute.For<IEventSequence>();
        _systemSequence.Append(Arg.Any<EventSourceId>(), Arg.Any<object>(), default, default, default, default, default, default, default)
            .Returns(call =>
            {
                _appended.Add(call.ArgAt<object>(1));
                return AppendResult.Success(CorrelationId.NotSet, EventSequenceNumber.First);
            });

        _storageCleanup = Substitute.For<IBranchStorageCleanup>();
        _silo.AddService(storage);
        _silo.AddService<TimeProvider>(_clock);
        _silo.AddProbe<IEventSequence>(_ => _systemSequence);
        _silo.AddProbe<IBranchStorageCleanup>(_ => _storageCleanup);
        _catalog = await _silo.CreateGrainAsync<BranchCatalog>(new BranchCatalogKey("shop", "tenant-a").ToString());
    }

    protected Task<BranchDescriptor> StartSimulation(BranchOrigin? origin = null) =>
        _catalog.Start("Simulation", "run-1", origin ?? BranchOrigin.Main, ["what-if"], new(TimeSpan.FromHours(10), TimeSpan.FromHours(5)));

    protected sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public long MonotonicTicks { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => MonotonicTicks;

        public override DateTimeOffset GetUtcNow() => Now;

        public void Advance(TimeSpan elapsed)
        {
            Now += elapsed;
            MonotonicTicks += elapsed.Ticks;
        }
    }
}
