// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_the_append_fails : given.a_capturer
{
    bool _baselineWasSaved;

    async Task Establish()
    {
        _sourceItems.Add(Item("active"));
        _appendResult = new(AppendManyResult.Failed(CorrelationId.New(), [new AppendError("Append refused")]));
        await Start();
        _baselineWasSaved = _observations.ContainsKey(_capture.Id);
        _appendResult = SuccessfulAppend();
    }

    async Task Because() => await Poll();

    [Fact] void should_not_advance_the_baseline_on_failure() => _baselineWasSaved.ShouldBeFalse();
    [Fact] void should_retry_with_the_same_key() => _appends[1].Keys.Single().ShouldEqual(_appends[0].Keys.Single());
    [Fact] void should_retry_with_the_same_event_content() => _appends[1].Events.Single().Content.ToJsonString().ShouldEqual(_appends[0].Events.Single().Content.ToJsonString());
    [Fact] void should_save_the_retried_item_after_the_append_succeeds() => ObservedStatus(Baseline).ShouldEqual("active");
}
