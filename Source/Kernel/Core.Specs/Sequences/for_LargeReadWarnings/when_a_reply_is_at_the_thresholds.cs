// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences.for_LargeReadWarnings;

public class when_a_reply_is_at_the_thresholds : given.a_warning_recorder
{
    [Theory]
    [InlineData(2, 4)]
    [InlineData(0, 0)]
    void should_not_warn_or_count_the_reply(int eventThreshold, int characterThreshold)
    {
        SetThresholds(eventThreshold, characterThreshold);

        Reply(Event(43, "ab"), Event(44, "cd"));

        _logs.ShouldBeEmpty();
        _counts.ShouldBeEmpty();
    }
}
