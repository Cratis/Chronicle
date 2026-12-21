// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

public class when_the_sink_cannot_write_exactly_once : given.a_save_changes_step
{
    void Establish()
    {
        _projection.IsEventSourceKeyed.Returns(false);
        _projection.SupportsExactlyOnceWrites.Returns(true);
        _sink.GuaranteesExactlyOnce = false;
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
    }

    async Task Because() => await CreateStep(guardWritesOnWatermark: true).Perform(_projection, _context);

    [Fact] void should_write_as_it_always_did() => WriteMode.ShouldEqual(SinkWriteMode.Always);

    [Fact] void should_report_that_the_projection_can_drift() =>
        _logger.ReceivedCalls().Any(call => call.GetMethodInfo().Name == "Log" && (LogLevel)call.GetArguments()[0]! == LogLevel.Error).ShouldBeTrue();
}
