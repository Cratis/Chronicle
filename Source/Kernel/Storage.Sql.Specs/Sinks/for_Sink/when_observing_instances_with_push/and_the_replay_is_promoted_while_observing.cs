// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_observing_instances_with_push;

/// <summary>
/// With polling set to five minutes, only a signal from the database can deliver a change in time. A subscription must
/// see a write, a replay promotion and a write to the promoted table, which got its trigger when it was promoted.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class and_the_replay_is_promoted_while_observing(PostgreSqlFixture fixture) : Contract.an_accumulating_read_model<PostgreSqlSinkHarness>
{
    readonly ObservedCounts _observed = new();
    ISink _otherSink;
    PostgreSqlSinkHarness _postgreSqlHarness;
    int[]? _initialPage;
    int[]? _pageAfterAWrite;
    int[]? _pageAfterThePromotion;
    int[]? _pageAfterAWriteToThePromotedTable;

    protected override PostgreSqlSinkHarness CreateHarness() => _postgreSqlHarness = new()
    {
        Fixture = fixture,
        Push = new LiveQueryPushOptions(TimeSpan.FromMinutes(5), TimeSpan.FromMilliseconds(20))
    };

    async Task Establish()
    {
        _otherSink = _postgreSqlHarness.CreateSinkForTheSameReadModel();
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
    }

    async Task Because()
    {
        _observed.Observe(_sink);
        _initialPage = await _observed.PageWhere(_ => true);

        await _otherSink.ApplyChanges(_key, ChangesetSettingCountTo(2), 42UL);
        _pageAfterAWrite = await _observed.PageWhere(counts => counts.Contains(2));

        await _otherSink.BeginReplay(ReplayContext());
        await _otherSink.ApplyChanges(_key, ChangesetSettingCountTo(3), 43UL);
        await _otherSink.ApplyChanges(new Key("counter-2", ArrayIndexers.NoIndexers), ChangesetSettingCountTo(7), 44UL);
        await _otherSink.EndReplay(ReplayContext());
        _pageAfterThePromotion = await _observed.PageWhere(counts => counts.Contains(7));

        await _otherSink.ApplyChanges(_key, ChangesetSettingCountTo(4), 45UL);
        _pageAfterAWriteToThePromotedTable = await _observed.PageWhere(counts => counts.Contains(4));
    }

    void Destroy() => _observed.Dispose();

    [Fact] void should_stream_the_initial_state() => _initialPage.ShouldContainOnly(1);
    [Fact] void should_stream_a_write_without_waiting_for_a_poll() => _pageAfterAWrite.ShouldContainOnly(2);
    [Fact] void should_stream_the_promotion_without_waiting_for_a_poll() => _pageAfterThePromotion.ShouldContainOnly(3, 7);
    [Fact] void should_stream_a_write_to_the_promoted_table_without_waiting_for_a_poll() => _pageAfterAWriteToThePromotedTable.ShouldContainOnly(4, 7);
}
