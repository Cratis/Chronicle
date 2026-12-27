// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting.given;

public class all_dependencies : for_SaveChanges.given.a_save_changes_step
{
    protected IProjectionFutures _futures;
    protected IChangesetStorage _changesetStorage;
    protected ISink _writingSink;

    void Establish()
    {
        _futures = Substitute.For<IProjectionFutures>();
        _changesetStorage = Substitute.For<IChangesetStorage>();
        _writingSink = Substitute.For<ISink>();
    }
}
