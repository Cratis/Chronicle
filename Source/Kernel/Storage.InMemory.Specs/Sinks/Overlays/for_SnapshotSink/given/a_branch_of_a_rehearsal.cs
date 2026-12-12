// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink.given;

/// <summary>
/// The rehearsal Staging sees main live and has nothing of its own yet. The branch What-if was started from Staging when
/// main's tail was <see cref="a_branch_of_main.ForkPoint"/>, so it sees main through Staging as main was then.
/// </summary>
public class a_branch_of_a_rehearsal : a_branch_of_main
{
    protected static readonly BranchScope _rehearsalScope = BranchScope.ForRehearsal(_namespace, "Staging");
    protected static readonly BranchScope _branchOfRehearsalScope = BranchScope.ForBranch(_namespace, "Staging", "what-if");
    protected InMemorySink _rehearsalOwn;
    protected InMemorySink _branchOfRehearsalOwn;
    protected OverlaySink _rehearsal;
    protected OverlaySink _branchOfRehearsal;

    void Establish()
    {
        _rehearsalOwn = new InMemorySink(ReadModel(), new Schemas.TypeFormats());
        _branchOfRehearsalOwn = new InMemorySink(ReadModel(), new Schemas.TypeFormats());
        _rehearsal = new(_rehearsalOwn, _main, new(_tombstoneStorage, _rehearsalScope.Suffix, _container));
        _branchOfRehearsal = new(_branchOfRehearsalOwn, _rehearsal, new(_tombstoneStorage, _branchOfRehearsalScope.Suffix, _container));
        _forkPoints.Clear();
        _forkPoints.Add(new(_branchOfRehearsalScope, ForkPoint, true));
        _overlays[_rehearsalScope] = _rehearsal;
        _overlays[_branchOfRehearsalScope] = _branchOfRehearsal;
    }

    void Destroy()
    {
        _rehearsalOwn.Dispose();
        _branchOfRehearsalOwn.Dispose();
    }
}
