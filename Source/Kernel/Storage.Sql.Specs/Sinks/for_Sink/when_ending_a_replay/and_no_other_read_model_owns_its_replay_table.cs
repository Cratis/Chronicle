// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

public abstract class and_no_other_read_model_owns_its_replay_table<THarness> : for_Sink.given.a_read_model_with_an_unrelated_neighbour<THarness>
    where THarness : ISqlSinkHarness, new()
{
    int? _primary;
    bool _claimsALiveTable;

    async Task Because()
    {
        var context = ReplayContext();
        await _sink.BeginReplay(context);
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(5), 42UL);
        await _sink.EndReplay(context);
        _primary = await CurrentCount();
        await using var inspection = OpenInspectionContext();
        _claimsALiveTable = await inspection.ReplayPromotions.AnyAsync(promotion => promotion.RevertContainerName == ReplayPromotion.TableClaimPrefix);
    }

    [Fact] public void should_not_claim_a_table_for_a_short_revert_name() => _claimsALiveTable.ShouldBeFalse();
    [Fact] public void should_promote_the_replay() => _primary.ShouldEqual(5);
    [Fact] public void should_read_the_registered_read_models_once_per_transition() => _registeredReads.ShouldEqual(2);
}
