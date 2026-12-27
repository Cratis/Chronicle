// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.given;

public class a_replay_with_writes_waiting_in_a_replaced_sink : a_reducer_replay_handler
{
    static readonly SinkTypeId _sinkType = "df371e5d-b244-48d0-aaad-f298a127dd92";

    protected bool _waitingWritesSent;
    protected Storage.Sinks.FailedPartition[] _failuresWhenSending = [];
    protected ISink _replacement;

    async Task Establish()
    {
        var original = _readModel with { Sink = new SinkDefinition(SinkConfigurationId.None, _sinkType) };
        var changed = original with { Indexes = [new IndexDefinition("added")] };

        // The replay has not ended, whether or not its bulk writes are flushed.
        _sink.IsInBulkMode.Returns(true);
        _sink.HasOpenWindow.Returns(true);

        _replacement = Substitute.For<ISink>();
        _replacement.EndBulk().Returns(Task.FromResult<IEnumerable<Storage.Sinks.FailedPartition>>([]));

        var factory = Substitute.For<ISinkFactory>();
        factory.TypeId.Returns(_sinkType);
        factory.CreateFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), original).Returns(_sink);
        factory.CreateFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), changed).Returns(_replacement);

        // Either way of emptying a sink sends what it holds back.
        _sink.EndBulk().Returns(_ => Send());
        _sink.EndBulk(Arg.Any<CancellationToken>()).Returns(_ => Send());
        _sink.FlushBulk().Returns(async _ => new BulkFlushResult(null, await Send()));

        var cache = new Storage.Sinks.Sinks("TheEventStore", "TheNamespace", new KnownInstancesOf<ISinkFactory>([factory]));
        _namespaceStorage.Sinks.Returns(cache);
        await cache.GetFor(original);

        _readModelGrain.GetDefinition().Returns(changed);
    }

    Task<IEnumerable<Storage.Sinks.FailedPartition>> Send()
    {
        // A write is only waiting once: whoever sends it first is told how it went.
        var failures = _waitingWritesSent ? [] : _failuresWhenSending;
        _waitingWritesSent = true;
        return Task.FromResult<IEnumerable<Storage.Sinks.FailedPartition>>(failures);
    }
}
