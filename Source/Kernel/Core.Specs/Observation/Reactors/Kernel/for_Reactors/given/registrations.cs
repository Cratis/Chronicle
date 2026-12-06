// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation.Reactors;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Reactors.Kernel.for_Reactors.given;

public class registrations : Specification
{
    protected Reactors _reactors;
    protected IObserver _observer;
    protected IAppendedEventsQueues _queues;
    protected IClusterMembershipService _membership;
    protected IClusterReleases _releases;
    protected ILogger<Reactors> _logger;
    protected IReactorDefinitionsStorage _definitions;
    protected IReactorDefinitionsStorage _otherDefinitions;
    protected ConcurrentDictionary<ReactorId, ReactorDefinition> _persisted = new();
    protected ConcurrentDictionary<ReactorId, ReactorDefinition> _otherPersisted = new();
    protected static readonly EventStoreName _eventStore = "first";
    protected static readonly EventStoreName _otherEventStore = "second";
    protected static readonly SiloAddress _localSilo = SiloAddress.FromParsableString("127.0.0.1:11111@1");

    protected virtual Type ReactorType => typeof(TenantReactor);

    void Establish()
    {
        var types = Substitute.For<ITypes>();
        types.FindMultiple<IReactor>().Returns([ReactorType]);
        var storage = Substitute.For<IStorage>();
        var first = Substitute.For<IEventStoreStorage>();
        var second = Substitute.For<IEventStoreStorage>();
        _definitions = Definitions(_persisted);
        _otherDefinitions = Definitions(_otherPersisted);
        first.Reactors.Returns(_definitions);
        second.Reactors.Returns(_otherDefinitions);
        storage.GetEventStore(_eventStore).Returns(first);
        storage.GetEventStore(_otherEventStore).Returns(second);
        var grainFactory = Substitute.For<IGrainFactory>();
        _observer = Substitute.For<IObserver>();
        grainFactory.GetGrain<IObserver>(Arg.Any<string>()).Returns(_observer);
        _queues = Substitute.For<IAppendedEventsQueues>();
        _queues.IsSubscribed(Arg.Any<ObserverKey>()).Returns(true);
        grainFactory.GetGrain<IAppendedEventsQueues>(Arg.Any<string>()).Returns(_queues);
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(new ClusterReleaseSummary([], 0, 0));
        _logger = Substitute.For<ILogger<Reactors>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        localSiloDetails.SiloAddress.Returns(_localSilo);
        _membership = Substitute.For<IClusterMembershipService>();
        _reactors = new(types, localSiloDetails, _membership, storage, grainFactory, _releases, _logger);
    }

    async Task Destroy() => await _reactors.DisposeAsync();

    protected virtual ReactorDefinition RoundTrip(ReactorDefinition definition) => definition;

    IReactorDefinitionsStorage Definitions(ConcurrentDictionary<ReactorId, ReactorDefinition> persisted)
    {
        var definitions = Substitute.For<IReactorDefinitionsStorage>();
        definitions.Has(Arg.Any<ReactorId>()).Returns(call => persisted.ContainsKey(call.Arg<ReactorId>()));
        definitions.Get(Arg.Any<ReactorId>()).Returns(call => persisted[call.Arg<ReactorId>()]);
        definitions.Save(Arg.Any<ReactorDefinition>()).Returns(call =>
        {
            var definition = call.Arg<ReactorDefinition>();
            persisted[definition.Identifier] = RoundTrip(definition);
            return Task.CompletedTask;
        });
        return definitions;
    }

    [Reactor(systemEventStoreOnly: false, defaultNamespaceOnly: false)]
    public class TenantReactor : Reactor
    {
        public Task NamespaceAdded(NamespaceAdded @event, EventContext context) => Task.CompletedTask;
    }
}
