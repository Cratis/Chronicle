// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Storage.Changes;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_storing_the_changeset.given;

public class a_changeset_storage_that_fails : for_SaveChanges.given.a_save_changes_step
{
    protected CapturingLogger<SaveChanges> _log;
    protected SaveChanges _step;
    protected Exception _failure;
    protected Exception _error;

    void Establish()
    {
        _log = new();
        var storage = Substitute.For<IChangesetStorage>();
        storage
            .Save(Arg.Any<ReadModelContainerName>(), Arg.Any<Key>(), Arg.Any<EventType>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CorrelationId>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>())
            .Returns(_ => Task.FromException(_failure));
        _step = new(_sink, storage, false, _log);
    }
}
