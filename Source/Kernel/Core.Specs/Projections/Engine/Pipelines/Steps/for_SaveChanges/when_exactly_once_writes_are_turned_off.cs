// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

public class when_exactly_once_writes_are_turned_off : given.a_save_changes_step
{
    void Establish()
    {
        _projection.IsEventSourceKeyed.Returns(false);
        _projection.SupportsExactlyOnceWrites.Returns(true);
    }

    async Task Because() => await CreateStep(guardWritesOnWatermark: false).Perform(_projection, _context);

    [Fact] void should_write_unconditionally() => WriteMode.ShouldEqual(SinkWriteMode.Always);
}
