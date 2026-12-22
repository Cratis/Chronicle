// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

public class when_asking_the_sink_whether_it_writes_exactly_once_fails : given.a_save_changes_step
{
    Exception _firstError;

    void Establish()
    {
        _projection.IsEventSourceKeyed.Returns(false);
        _projection.SupportsExactlyOnceWrites.Returns(true);
        _sink.GuaranteeFailure = new TimeoutException();
    }

    async Task Because()
    {
        var step = CreateStep(guardWritesOnWatermark: true);
        _firstError = await Catch.Exception(async () => await step.Perform(_projection, _context));
        _sink.GuaranteeFailure = null;
        await step.Perform(_projection, _context);
    }

    [Fact] void should_fail_the_event_it_was_asked_for() => _firstError.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_write_the_retried_event_exactly_once() => WriteMode.ShouldEqual(SinkWriteMode.ExactlyOnce);
}
