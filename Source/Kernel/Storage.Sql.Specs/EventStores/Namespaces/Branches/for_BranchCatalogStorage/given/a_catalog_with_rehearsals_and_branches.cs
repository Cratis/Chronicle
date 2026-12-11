// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches.for_BranchCatalogStorage.given;

public class a_catalog_with_rehearsals_and_branches : Namespaces.given.a_migrated_namespace_database
{
    protected static readonly DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    protected BranchCatalogStorage _storage;
    protected BranchDescriptor _staging;
    protected BranchDescriptor _firstSimulation;
    protected BranchDescriptor _discardedSimulation;
    protected BranchDescriptor _otherBranch;

    async Task Establish()
    {
        _storage = new(_eventStore, _namespace, _database);
        var lease = new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1));
        _staging = BranchDescriptor.ForRehearsal("Staging", true, _now);
        _firstSimulation = BranchDescriptor.ForBranch("Simulation", "run-1", BranchOrigin.Main, 10UL, ["what-if", "q3"], lease, _now);
        _discardedSimulation = BranchDescriptor.ForBranch("Simulation", "run-2", "Staging", 12UL, [], lease, _now) with { Status = BranchStatus.Discarded };
        _otherBranch = BranchDescriptor.ForBranch("Forecast", "run-1", BranchOrigin.Main, 10UL, [], lease, _now) with { Status = BranchStatus.Expired };

        await _storage.Save(_staging);
        await _storage.Save(_firstSimulation);
        await _storage.Save(_discardedSimulation);
        await _storage.Save(_otherBranch);
    }
}
