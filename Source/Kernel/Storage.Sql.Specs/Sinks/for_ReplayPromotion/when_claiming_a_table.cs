// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_ReplayPromotion;

public class when_claiming_a_table : Specification
{
    const string Table = "a-live-table";

    ReplayPromotion _claim;

    void Because() => _claim = ReplayPromotion.TableClaimFor(Table);

    [Fact] void should_claim_the_physical_table() => _claim.BackupTableName.ShouldEqual(Table);
    [Fact] void should_not_assign_the_claim_to_a_logical_container() => _claim.ContainerName.ShouldEqual(Table);
    [Fact] void should_use_one_identity_per_physical_table() => _claim.Id.ShouldEqual(ReplayPromotion.TableClaimFor(Table).Id);
    [Fact] void should_distinguish_physical_tables() => _claim.Id.ShouldNotEqual(ReplayPromotion.TableClaimFor("another-table").Id);
    [Fact] void should_not_mistake_a_claim_for_a_revert_marker() => _claim.Id.ShouldNotEqual(ReplayPromotion.IdentifierFor(_claim.RevertContainerName, Table));
}
