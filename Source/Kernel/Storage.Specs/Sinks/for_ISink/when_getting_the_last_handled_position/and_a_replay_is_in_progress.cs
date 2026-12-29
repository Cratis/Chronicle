// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

public abstract class and_a_replay_is_in_progress<THarness> : given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    static readonly Key _replayOnlyKey = new("replay-only", ArrayIndexers.NoIndexers);
    LastHandledPosition _result;
    LastHandledPosition _replayOnly;

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
        await _sink.BeginReplay(ReplayContext());
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(2), 43UL);
        await _sink.ApplyChanges(_replayOnlyKey, ChangesetSettingCountTo(3), 44UL);
    }

    async Task Because()
    {
        _result = await _sink.GetLastHandledPosition(_key);
        _replayOnly = await _sink.GetLastHandledPosition(_replayOnlyKey);
    }

    [Fact] public void should_report_the_live_position() => _result.ShouldEqual(LastHandledPosition.At(42UL));
    [Fact] public void should_not_see_a_row_present_only_in_the_replay() => _replayOnly.ShouldEqual(LastHandledPosition.NoRow);
}
