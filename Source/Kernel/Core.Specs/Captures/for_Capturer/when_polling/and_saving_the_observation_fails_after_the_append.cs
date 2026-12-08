// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_saving_the_observation_fails_after_the_append : given.a_capturer
{
    CaptureObservation _baselineAfterReplay;
    int _sourceReadsAfterReplay;

    async Task Establish()
    {
        _sourceItems.Add(Item("active"));
        _failSavingOnce = _capture.Id;
        await Start();
        _sourceItems[0]["status"] = "inactive";
        _appendResult = SuccessfulAppend(AppendOutcome.AlreadyAppended);
    }

    async Task Because()
    {
        await Poll();
        _baselineAfterReplay = Baseline;
        _sourceReadsAfterReplay = _sourceReads;
        _appendResult = SuccessfulAppend();
        await Poll();
    }

    [Fact] void should_not_read_the_source_while_replaying() => _sourceReadsAfterReplay.ShouldEqual(1);
    [Fact] void should_retry_with_the_same_key() => _appends[1].Keys.Single().ShouldEqual(_appends[0].Keys.Single());
    [Fact] void should_retry_with_the_same_event_content() => _appends[1].Events.Single().Content.ToJsonString().ShouldEqual(_appends[0].Events.Single().Content.ToJsonString());
    [Fact] void should_commit_the_original_target_when_the_existing_append_is_confirmed() => ObservedStatus(_baselineAfterReplay).ShouldEqual("active");
    [Fact] void should_append_the_intervening_change_on_the_following_poll() => _appends[2].Events.Single().Content["status"]!.GetValue<string>().ShouldEqual("inactive");
    [Fact] void should_use_a_new_key_for_the_intervening_change() => _appends[2].Keys.Single().ShouldNotEqual(_appends[0].Keys.Single());
}
