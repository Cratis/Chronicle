// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_saving_the_pending_cycle_fails : given.a_capturer
{
    int _appendsBeforeRetry;
    bool _baselineWasSaved;

    async Task Establish()
    {
        _sourceItems.Add(Item("active"));
        _failSavingOnce = PendingId;
        await Start();
        _appendsBeforeRetry = _appends.Count;
        _baselineWasSaved = _observations.ContainsKey(_capture.Id);
    }

    async Task Because() => await Poll();

    [Fact] void should_not_append_without_a_saved_pending_cycle() => _appendsBeforeRetry.ShouldEqual(0);
    [Fact] void should_not_save_the_baseline_when_the_pending_write_fails() => _baselineWasSaved.ShouldBeFalse();
    [Fact] void should_append_the_item_on_the_next_poll() => _appends.Single().Events.Single().EventSourceId.Value.ShouldEqual(ItemKey);
    [Fact] void should_save_the_observation_on_the_next_poll() => ObservedStatus(Baseline).ShouldEqual("active");
}
