// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences.for_EventSequenceQuerying.when_reading_a_page;

public class and_the_history_subject_is_erased : given.a_page_with_protected_history
{
    void Establish() => _releasedValue = string.Empty;

    async Task Because() => await ReadPage();

    [Fact] void should_withhold_every_generation() => _result[0].GenerationalContent.ShouldBeEmpty();
    [Fact] void should_withhold_original_content() => _result[0].OriginalContent.ShouldEqual(string.Empty);
    [Fact] void should_withhold_revisions() => _result[0].Revisions.ShouldBeEmpty();
    [Fact] void should_tell_that_history_was_withheld() => _result[0].HistoryWithheld.ShouldBeTrue();
}
