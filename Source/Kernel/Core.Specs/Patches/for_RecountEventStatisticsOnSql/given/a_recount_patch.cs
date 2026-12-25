// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Patches;
using Cratis.Chronicle.Projections.Kernel;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RecountEventStatisticsOnSql.given;

public class a_recount_patch : Specification
{
    protected const string StatisticsObserverId = "$system.statistics.event-types";

    protected EventStoreName _eventStore = "some-event-store";
    protected EventStoreNamespaceName _namespace = "some-namespace";
    protected RecountEventStatisticsOnSql _patch;
    protected IKernelProjections _kernelProjections;
    protected IObserver _observer;
    protected IObserverDefinitionsStorage _definitions;
    protected IObserverStateStorage _states;
    protected ObserverKey _observerKey;
    protected IGrainFactory _grainFactory;
    protected List<string> _calls;

    protected virtual string StorageType => "postgresql";

    void Establish()
    {
        _calls = [];
        _observerKey = new(StatisticsObserverId, _eventStore, _namespace, EventSequenceId.Log);
        var storage = Substitute.For<IStorage>();
        _grainFactory = Substitute.For<IGrainFactory>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        var namespaces = Substitute.For<INamespaces>();
        _definitions = Substitute.For<IObserverDefinitionsStorage>();
        _states = Substitute.For<IObserverStateStorage>();
        _observer = Substitute.For<IObserver>();
        _kernelProjections = Substitute.For<IKernelProjections>();

        storage.GetEventStores().Returns(Task.FromResult<IEnumerable<EventStoreName>>([_eventStore]));
        storage.GetEventStore(_eventStore).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(_namespace).Returns(namespaceStorage);
        eventStoreStorage.Observers.Returns(_definitions);
        namespaceStorage.Observers.Returns(_states);
        _grainFactory.GetGrain<INamespaces>(_eventStore).Returns(namespaces);
        namespaces.GetAll().Returns(Task.FromResult<IEnumerable<EventStoreNamespaceName>>([_namespace]));
        _grainFactory.GetGrain<IObserver>(_observerKey).Returns(_observer);
        _states.GetAllWithoutProvisioning().Returns(Task.FromResult<IEnumerable<ObserverState>>([new ObserverState { Identifier = StatisticsObserverId }]));
        _definitions.Has(StatisticsObserverId).Returns(true);
        _definitions.Get(StatisticsObserverId).Returns(Task.FromResult(
            new ObserverDefinition(StatisticsObserverId, EventTypeSet.From([]), EventSequenceId.Log, ObserverType.Projection, ObserverOwner.Kernel, true)));
        _kernelProjections.DiscoverAndRegister(_eventStore).Returns(_ =>
        {
            _calls.Add("register");
            return Task.CompletedTask;
        });
        _observer.Replay().Returns(_ =>
        {
            _calls.Add("replay");
            return Task.FromResult(JobId.New());
        });

        var options = Options.Create(new ChronicleOptions { Storage = new Configuration.Storage { Type = StorageType } });
        _patch = new RecountEventStatisticsOnSql(storage, _kernelProjections, _grainFactory, options, NullLogger<RecountEventStatisticsOnSql>.Instance);
    }
}
