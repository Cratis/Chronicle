// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_reading_from_a_reducer;

public class and_the_subject_of_the_events_is_erased : given.a_reducer_over_a_protected_event
{
    void Establish() => _erasedSubject = Subject;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_give_neither_the_values_nor_the_history(bool byKey)
    {
        await Read(byKey);

        var received = _received[0];
        received.HistoryWithheld.ShouldBeTrue();
        received.OriginalContent.ShouldEqual(string.Empty);
        received.GenerationalContent.ShouldBeEmpty();
        received.Revisions.ShouldBeEmpty();
        Result.GetProperty("name").GetString().ShouldEqual(string.Empty);
        Result.GetProperty("copy").GetString().ShouldEqual(string.Empty);
        Result.GetProperty("alias").GetString().ShouldEqual(string.Empty);
        KeyWasCreated().ShouldBeFalse();
    }
}
