// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

public class when_the_sink_reports_the_write_superseded : given.a_save_changes_step
{
    IChangesetStorage _changesetStorage;
    SaveChanges _step;
    ProjectionEventContext _result;

    void Establish()
    {
        var sink = Substitute.For<ISink>();
        sink.ApplyChangesWithResult(_context.Key, _context.Changeset, _context.EventSequenceNumber, SinkWriteMode.OnlyWhenAdvancingWatermark)
            .Returns(SinkWriteResult.Superseded);
        _changesetStorage = Substitute.For<IChangesetStorage>();
        _step = new SaveChanges(sink, _changesetStorage, true, Substitute.For<ILogger<SaveChanges>>());
    }

    async Task Because() => _result = await _step.Perform(_projection, _context);

    [Fact] async Task should_not_save_the_changeset() =>
        await _changesetStorage.DidNotReceiveWithAnyArgs().Save(default!, default!, default!, default!, default!, default!);

    [Fact] void should_mark_the_context_superseded() => _result.IsSuperseded.ShouldBeTrue();
}
