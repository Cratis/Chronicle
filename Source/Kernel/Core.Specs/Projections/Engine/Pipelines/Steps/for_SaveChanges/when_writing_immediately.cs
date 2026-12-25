// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

public class when_writing_immediately : given.a_save_changes_step
{
    ISink _writingSink;

    void Establish()
    {
        _context = _context with { WriteImmediately = true };
        _writingSink = Substitute.For<ISink>();
        _writingSink.ApplyChangesImmediatelyWithResult(_context.Key, _context.Changeset, _context.EventSequenceNumber, SinkWriteMode.OnlyWhenAdvancingWatermark)
            .Returns(SinkWriteResult.Applied([]));
    }

    async Task Because() => await new SaveChanges(_writingSink, Substitute.For<IChangesetStorage>(), true, Substitute.For<ILogger<SaveChanges>>()).Perform(_projection, _context);

    [Fact] void should_use_the_immediate_write() => _writingSink.Received(1).ApplyChangesImmediatelyWithResult(_context.Key, _context.Changeset, _context.EventSequenceNumber, SinkWriteMode.OnlyWhenAdvancingWatermark);
    [Fact] void should_not_buffer_the_write() => _writingSink.DidNotReceive().ApplyChangesWithResult(_context.Key, _context.Changeset, _context.EventSequenceNumber, SinkWriteMode.OnlyWhenAdvancingWatermark);
}
