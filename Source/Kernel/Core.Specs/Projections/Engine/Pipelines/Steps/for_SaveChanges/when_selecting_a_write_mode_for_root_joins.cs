// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

[PerFactSpecificationLifecycle]
public class when_selecting_a_write_mode_for_root_joins : given.a_save_changes_step
{
    [Fact]
    public async Task should_report_missing_join_support_once_without_disabling_document_writes()
    {
        _projection.IsEventSourceKeyed.Returns(true);
        _projection.SupportsExactlyOnceJoinWrites.Returns(true);
        var sink = Substitute.For<ISink>();
        sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document).Returns(true);
        sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins).Returns(false);
        sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(SinkWriteResult.Applied([]));
        _logger.IsEnabled(LogLevel.Error).Returns(true);
        var step = new SaveChanges(sink, Substitute.For<IChangesetStorage>(), true, _logger);

        await step.Perform(_projection, _context with { IsNewInstance = false });
        await step.Perform(_projection, _context with { IsNewInstance = false });
        await sink.Received(2).ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), SinkWriteMode.OnlyWhenAdvancingWatermark);

        _projection.SupportsExactlyOnceJoinWrites.Returns(false);
        _projection.SupportsExactlyOnceWrites.Returns(true);
        await step.Perform(_projection, _context);

        await sink.Received(1).ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), SinkWriteMode.ExactlyOnce);
        await sink.Received(1).CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins);
        await sink.Received(1).CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document);
        _logger.ReceivedCalls().Count(call => call.GetMethodInfo().Name == "Log" &&
            ((EventId)call.GetArguments()[1]!).Name == "SinkCannotWriteExactlyOnce").ShouldEqual(1);
    }

    [Fact]
    public async Task should_write_exactly_once_after_a_transient_capability_check_failure()
    {
        _projection.SupportsExactlyOnceJoinWrites.Returns(true);
        _projection.EventSequenceId.Returns(EventSequenceId.Log);
        var writer = new ProjectionSinkWriter(_projection.Identifier, EventSequenceId.Log);
        var sink = Substitute.For<ISink>();
        var failure = new InvalidOperationException("injected");
        sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins).Returns(Task.FromException<bool>(failure), Task.FromResult(true));
        sink.ApplyRootJoinChanges(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), writer)
            .Returns(SinkWriteResult.Applied([]));
        var step = new SaveChanges(sink, Substitute.For<IChangesetStorage>(), true, _logger);

        (await Catch.Exception(async () => await step.Perform(_projection, _context))).ShouldEqual(failure);
        await step.Perform(_projection, _context);

        await sink.Received(1).ApplyRootJoinChanges(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), writer);
    }

    [Fact]
    public async Task should_write_to_a_capable_sink_that_keeps_no_positions()
    {
        _projection.SupportsExactlyOnceJoinWrites.Returns(true);
        _projection.EventSequenceId.Returns(EventSequenceId.Log);
        var step = new SaveChanges(NullSink.Instance, Substitute.For<IChangesetStorage>(), true, _logger);

        (await Catch.Exception(async () => await step.Perform(_projection, _context))).ShouldBeNull();
    }

    [Theory]
    [InlineData(true, true, false, SinkWriteMode.ExactlyOnceRootJoins)]
    [InlineData(true, true, true, SinkWriteMode.ExactlyOnceRootJoins)]
    [InlineData(false, true, false, SinkWriteMode.Always)]
    [InlineData(true, false, false, SinkWriteMode.Always)]
    public async Task should_only_request_exactly_once_for_a_capable_sink_when_enabled(bool capable, bool enabled, bool createsInstance, SinkWriteMode expected)
    {
        _projection.IsEventSourceKeyed.Returns(false);
        _projection.SupportsExactlyOnceJoinWrites.Returns(true);
        var sink = Substitute.For<ISink>();
        sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins).Returns(capable);
        var mode = SinkWriteMode.FencedGlobal;
        sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Do<SinkWriteMode>(value => mode = value))
            .Returns(SinkWriteResult.Applied([]));
        sink.ApplyRootJoinChanges(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Do<ProjectionSinkWriter>(_ => mode = SinkWriteMode.ExactlyOnceRootJoins))
            .Returns(SinkWriteResult.Applied([]));
        var step = new SaveChanges(sink, Substitute.For<IChangesetStorage>(), enabled, Substitute.For<ILogger<SaveChanges>>());

        await step.Perform(_projection, _context with { IsNewInstance = createsInstance });

        mode.ShouldEqual(expected);
    }
}
