// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_an_empty_replay_reaches_the_live_table_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    bool _claimedAfterReplay;
    bool _claimedAfterRetention;
    int? _liveAfterRetention;
    bool _liveAfterRemoval;
    int _claimsAfterRemoval;

    protected override int Length => 63;

    Task Establish() => Write(5);

    async Task Because()
    {
        await _sink.BeginReplay(FirstReplay);
        await _sink.EndReplay(FirstReplay);
        _claimedAfterReplay = await ClaimedInEarlierRelease(FirstBackup);

        await _sink.Remove(FirstReplay.RevertContainerName);
        _liveAfterRetention = await TableExists(Container) ? await StoredCount(Container) : null;
        _claimedAfterRetention = await ClaimedInEarlierRelease(FirstBackup);

        await _sink.Remove(FirstReplay.ContainerName);
        _liveAfterRemoval = await TableExists(Container);
        _claimsAfterRemoval = await TableClaimCount();
    }

    [Fact] void should_protect_the_live_table_even_without_a_backup() => _claimedAfterReplay.ShouldBeTrue();
    [Fact] void should_keep_the_live_rows_when_pruning_the_revert_name() => _liveAfterRetention.ShouldEqual(5);
    [Fact] void should_keep_the_claim_when_pruning_the_revert_name() => _claimedAfterRetention.ShouldBeTrue();
    [Fact] void should_drop_the_live_table_when_removing_its_container() => _liveAfterRemoval.ShouldBeFalse();
    [Fact] void should_remove_the_claim_when_dropping_the_live_table() => _claimsAfterRemoval.ShouldEqual(0);
}
