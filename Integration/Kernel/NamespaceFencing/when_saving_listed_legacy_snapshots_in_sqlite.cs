// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[Collection(ListedLegacySnapshotCollection.Name)]
public class when_saving_listed_legacy_snapshots_in_sqlite(when_saving_listed_legacy_snapshots_in_sqlite.context context) : Given<when_saving_listed_legacy_snapshots_in_sqlite.context>(context)
{
    [Fact] Task should_save_once_through_the_first_incarnation_fence() => Context.OpenAndSave();
    [Fact] Task should_refuse_a_snapshot_dispatched_after_removal() => Context.RemoveBeforeDispatch();

    public class context(ListedLegacySnapshotFixture fixture) : given.a_listed_legacy_snapshot(fixture)
    {
        protected override bool UseSqlite => true;
    }
}
