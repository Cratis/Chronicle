// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting.given;

/// <summary>
/// The event adds another child, so the waiting change is saved in a write of its own, by a sink the spec decides the answers of.
/// </summary>
public class a_waiting_change_saved_on_its_own : a_waiting_change_to_a_child
{
    protected ISink _writingSink;

    protected virtual IEnumerable<FailedPartition> FailuresOfTheEvent => [];

    protected virtual Task<IEnumerable<FailedPartition>> SaveOfTheWaitingChange => Task.FromResult<IEnumerable<FailedPartition>>([]);

    void Establish()
    {
        _changes.AddChild<ExpandoObject>("[children]", "id", Second, [SetName("[children].name", "before")], IndexersFor(Second));

        // A buffered write answers before it is made, so its failure is reported by the next immediate write.
        _writingSink = Substitute.For<ISink>();
        _writingSink.ApplyChangesWithResult(default!, default!, default!, default).ReturnsForAnyArgs(Task.FromResult(SinkWriteResult.Applied([])));
        _writingSink.ApplyChangesImmediatelyWithResult(default!, default!, default!, default).ReturnsForAnyArgs(_ => Task.FromResult(SinkWriteResult.Applied(FailuresOfTheEvent)));
        _writingSink.ApplyChangesImmediately(default!, default!, default!, default).ReturnsForAnyArgs(_ => SaveOfTheWaitingChange);
        _step = new SaveChanges(_writingSink, _changesetStorage, false, _logger, _futures);
    }

    protected Task SaveWaitingChange() => Save("[children].name", IndexersFor(First));
}
