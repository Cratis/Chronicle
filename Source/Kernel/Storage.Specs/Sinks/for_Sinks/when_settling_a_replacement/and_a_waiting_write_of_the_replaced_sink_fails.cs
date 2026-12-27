// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.when_settling_a_replacement;

public class and_a_waiting_write_of_the_replaced_sink_fails : given.a_sink_with_an_open_window
{
    static readonly EventSequenceNumber _failedAt = 42UL;

    FailedPartition _failure;
    IEnumerable<FailedPartition> _result;

    void Establish()
    {
        _failure = new FailedPartition(new Key("partition", ArrayIndexers.NoIndexers), _failedAt);
        _sink.EndBulk().Returns(Task.FromResult<IEnumerable<FailedPartition>>([_failure]));
    }

    async Task Because()
    {
        ISinks sinks = _sinks;
        await sinks.GetFor(_model);
        await sinks.GetFor(_changed);
        _windowOpen = false;
        _result = await sinks.SettleReplacement(_changed, false);
    }

    [Fact] void should_report_the_failed_partition() => _result.ShouldContain(_failure);
}
