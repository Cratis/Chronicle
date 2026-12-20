// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

public class when_selecting_a_write_mode_for_root_joins : given.a_save_changes_step
{
    [Theory]
    [InlineData(true, true, false, SinkWriteMode.ExactlyOnce)]
    [InlineData(true, true, true, SinkWriteMode.ExactlyOnce)]
    [InlineData(false, true, false, SinkWriteMode.Always)]
    [InlineData(true, false, false, SinkWriteMode.Always)]
    public async Task should_only_request_exactly_once_for_a_capable_sink_when_enabled(bool capable, bool enabled, bool createsInstance, SinkWriteMode expected)
    {
        _projection.IsEventSourceKeyed.Returns(false);
        _projection.SupportsExactlyOnceJoinWrites.Returns(true);
        var sink = Substitute.For<ISink>();
        sink.SupportsExactlyOnceJoinWrites.Returns(capable);
        var mode = SinkWriteMode.FencedGlobal;
        sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Do<SinkWriteMode>(value => mode = value))
            .Returns(SinkWriteResult.Applied([]));
        var step = new SaveChanges(sink, Substitute.For<IChangesetStorage>(), enabled, Substitute.For<ILogger<SaveChanges>>());

        await step.Perform(_projection, _context with { IsNewInstance = createsInstance });

        mode.ShouldEqual(expected);
    }
}
