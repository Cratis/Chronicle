// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_beginning_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_another_long_container_name_is_replaying_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.an_accumulating_sql_read_model<PostgreSqlSinkHarness>
{
    static readonly string _firstContainer = $"{new string('x', 59)}a";
    static readonly string _secondContainer = $"{new string('x', 59)}b";
    ISink _first;
    ISink _second;
    int? _firstRebuiltAfterSecondBegan;
    int? _firstPromoted;
    int? _secondPromoted;

    protected override PostgreSqlSinkHarness CreateSqlHarness() => new() { Fixture = fixture };

    async Task Establish()
    {
        _first = _sqlHarness.CreateSink(CreateReadModelDefinition() with { Identifier = "first-read-model", ContainerName = _firstContainer });
        _second = _sqlHarness.CreateSink(CreateReadModelDefinition() with { Identifier = "second-read-model", ContainerName = _secondContainer });
        await _first.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
        await _second.ApplyChanges(_key, ChangesetSettingCountTo(2), 41UL);
    }

    async Task Because()
    {
        var first = ReplayContext() with { ContainerName = _firstContainer, RevertContainerName = $"{_firstContainer}-20260607110000-11111111" };
        var second = ReplayContext() with { ContainerName = _secondContainer, RevertContainerName = $"{_secondContainer}-20260607110000-22222222" };

        await _first.BeginReplay(first);
        await _first.ApplyChanges(_key, ChangesetSettingCountTo(3), 42UL);
        await _second.BeginReplay(second);
        _firstRebuiltAfterSecondBegan = await CurrentCountOrNull(_first);
        await _second.ApplyChanges(_key, ChangesetSettingCountTo(4), 42UL);
        await _first.EndReplay(first);
        await _second.EndReplay(second);

        _firstPromoted = await PrimaryCount(_first);
        _secondPromoted = await PrimaryCount(_second);
    }

    [Fact] void should_use_container_names_of_60_bytes() => _firstContainer.Length.ShouldEqual(60);
    [Fact] void should_use_container_names_sharing_their_first_56_bytes() => _firstContainer[..56].ShouldEqual(_secondContainer[..56]);
    [Fact] void should_keep_the_first_rebuilt_document_when_the_second_replay_begins() => _firstRebuiltAfterSecondBegan.ShouldEqual(3);
    [Fact] void should_promote_what_the_first_replay_produced() => _firstPromoted.ShouldEqual(3);
    [Fact] void should_promote_what_the_second_replay_produced() => _secondPromoted.ShouldEqual(4);

    async Task<int?> PrimaryCount(ISink sink)
    {
        var instance = await sink.FindInPrimaryOrDefault(_key);
        return instance is null ? null : Convert.ToInt32(((IDictionary<string, object?>)instance)["count"], CultureInfo.InvariantCulture);
    }
}
