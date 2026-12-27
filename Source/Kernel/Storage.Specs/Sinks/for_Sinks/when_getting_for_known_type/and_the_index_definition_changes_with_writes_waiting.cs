// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.when_getting_for_known_type;

public class and_the_index_definition_changes_with_writes_waiting : given.a_sink_factory
{
    ReadModelDefinition _changed;
    bool _waitingWritesSent;

    void Establish()
    {
        _changed = _model with { Indexes = [new IndexDefinition("added")] };
        _factory.CreateFor(string.Empty, string.Empty, _changed).Returns(Substitute.For<ISink>());

        // Either way of emptying a sink sends what it holds back.
        _sink.EndBulk().Returns(_ => Send());
        _sink.EndBulk(Arg.Any<CancellationToken>()).Returns(_ => Send());
        _sink.FlushBulk().Returns(_ =>
        {
            _waitingWritesSent = true;
            return Task.FromResult(new BulkFlushResult(null, []));
        });
    }

    async Task Because()
    {
        await _sinks.GetFor(_model);
        await _sinks.GetFor(_changed);
    }

    [Fact] void should_send_the_waiting_writes_of_the_replaced_sink() => _waitingWritesSent.ShouldBeTrue();

    Task<IEnumerable<FailedPartition>> Send()
    {
        _waitingWritesSent = true;
        return Task.FromResult<IEnumerable<FailedPartition>>([]);
    }
}
