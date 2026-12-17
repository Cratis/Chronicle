// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_the_event_generation_changes_after_the_append : given.a_capturer
{
    async Task Establish()
    {
        _sourceItems.Add(Item("active"));
        _failSavingOnce = _capture.Id;
        await Start();
        _latestEventTypeGeneration = 2U;
        _appendResult = SuccessfulAppend(AppendOutcome.AlreadyAppended);
    }

    async Task Because() => await Poll();

    [Fact] void should_retry_with_the_original_event_type() => _appends[1].Events.Single().EventType.ShouldEqual(_appends[0].Events.Single().EventType);
    [Fact] void should_commit_the_pending_target() => ObservedStatus(Baseline).ShouldEqual("active");
    [Fact] void should_clear_the_pending_cycle() => _observations[PendingId].Items.Count.ShouldEqual(0);
}
