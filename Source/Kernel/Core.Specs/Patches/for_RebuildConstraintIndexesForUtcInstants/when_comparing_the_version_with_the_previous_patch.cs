// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Patches;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForUtcInstants;

public class when_comparing_the_version_with_the_previous_patch : given.a_rebuild_constraint_indexes_for_utc_instants_patch
{
    bool _runsAfterPreviousPatch;

    void Because()
    {
        var previous = new RepeatMoveSystemEventStoreDatabases(_storage, NullLogger<RepeatMoveSystemEventStoreDatabases>.Instance);
        _runsAfterPreviousPatch = _patch.Version > previous.Version;
    }

    [Fact] void should_run_after_the_previous_patch() => _runsAfterPreviousPatch.ShouldBeTrue();
}
