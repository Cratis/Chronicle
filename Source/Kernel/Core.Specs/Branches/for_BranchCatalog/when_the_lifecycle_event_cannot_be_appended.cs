// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchCatalog;

public class when_the_lifecycle_event_cannot_be_appended : given.a_branch_catalog
{
    Exception _error;
    Concepts.Branches.BranchDescriptor? _saved;

    void Establish() =>
        _systemSequence.Append(Arg.Any<EventSourceId>(), Arg.Any<object>(), default, default, default, default, default, default, default)
            .Returns(AppendResult.Failed(CorrelationId.NotSet, [new AppendError("unavailable")]));

    async Task Because()
    {
        _error = await Catch.Exception(() => StartSimulation());
        _saved = await _storage.Get("Simulation", "run-1");
    }

    [Fact] void should_fail() => _error.ShouldBeOfExactType<BranchLifecycleEventCouldNotBeAppended>();
    [Fact] void should_not_save_the_branch() => _saved.ShouldBeNull();
}
