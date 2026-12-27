// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_ending_replay;

/// <summary>
/// Every server begins and ends a replay, and each keeps the replay context it established itself. Only the server that
/// promotes the replay moves the read model aside, so only its name for the revert container is a container that exists.
/// </summary>
public class and_every_server_ends_it : given.a_reducer_replay_handler
{
    readonly List<ReadModelContainerName> _containers = [];
    readonly TestKitSilo _silo = new();
    ReadModelReplayManager _manager;
    ReducerReplayHandler _firstServer;
    ReducerReplayHandler _secondServer;

    async Task Establish()
    {
        // What both servers share: the stored context, the live read model and the replay manager.
        var shared = new SharedReplayContextsStorage();
        _sink.EndReplay(Arg.Any<ReplayContext>()).Returns(callInfo =>
        {
            if (_containers.Count == 0)
            {
                _containers.Add(callInfo.Arg<ReplayContext>().RevertContainerName);
            }

            return Task.FromResult<IEnumerable<FailedPartition>>([]);
        });
        _sink.GetContainerPresence(Arg.Any<ReadModelContainerName>()).Returns(callInfo =>
            _containers.Contains(callInfo.Arg<ReadModelContainerName>()) ? ContainerPresence.Present : ContainerPresence.Missing);
        _sinks.GetWithoutProvisioning(_readModel).Returns(_sink);
        var readModels = Substitute.For<IReadModelDefinitionsStorage>();
        readModels.Get(_readModelIdentifier).Returns(_readModel);
        _eventStoreStorage.ReadModels.Returns(readModels);
        _silo.AddService(_storage);
        _manager = await _silo.CreateGrainAsync<ReadModelReplayManager>(
            new ReadModelReplayManagerGrainKey(_observerDetails.Key.EventStore, _observerDetails.Key.Namespace, _readModelIdentifier));
        _grainFactory.GetGrain<IReadModelReplayManager>(Arg.Any<string>()).Returns(_manager);

        _firstServer = ServerWith(new ReplayContexts(shared));
        _secondServer = ServerWith(new ReplayContexts(shared));
    }

    async Task Because()
    {
        await _firstServer.BeginReplayFor(_observerDetails);
        await _secondServer.BeginReplayFor(_observerDetails);
        await _firstServer.EndReplayFor(_observerDetails);
        await _secondServer.EndReplayFor(_observerDetails);
    }

    [Fact] void should_have_moved_the_read_model_aside_once() => _containers.Count.ShouldEqual(1);
    [Fact] async Task should_only_record_the_revert_container_that_exists() => (await _manager.GetOccurrences()).Select(_ => _.RevertContainerName).ShouldContainOnly(_containers);

    ReducerReplayHandler ServerWith(IReplayContexts replayContexts)
    {
        var storage = Substitute.For<IStorage>();
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(namespaceStorage);
        eventStoreStorage.Reducers.Returns(_reducers);
        namespaceStorage.ReplayContexts.Returns(replayContexts);
        namespaceStorage.Sinks.Returns(_sinks);

        return new(
            _reducerMediator,
            _grainFactory,
            storage,
            Options.Create(new Configuration.ChronicleOptions()),
            NullLogger<ReducerReplayHandler>.Instance);
    }

    sealed class SharedReplayContextsStorage : IReplayContextsStorage
    {
        readonly Dictionary<ReadModelIdentifier, ReplayContext> _stored = [];

        public Task Save(ReplayContext context)
        {
            _stored[context.Type.Identifier] = context;
            return Task.CompletedTask;
        }

        public Task<Result<ReplayContext, GetContextError>> TryGet(ReadModelIdentifier readModel) => Task.FromResult(
            _stored.TryGetValue(readModel, out var context)
                ? Result.Success<ReplayContext, GetContextError>(context)
                : Result.Failed<ReplayContext, GetContextError>(GetContextError.NotFound));

        public Task Remove(ReadModelIdentifier readModel)
        {
            _stored.Remove(readModel);
            return Task.CompletedTask;
        }
    }
}
