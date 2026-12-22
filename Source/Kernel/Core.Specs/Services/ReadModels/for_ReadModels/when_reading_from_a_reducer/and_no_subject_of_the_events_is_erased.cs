// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_reading_from_a_reducer;

public class and_no_subject_of_the_events_is_erased : given.a_reducer_over_a_protected_event
{
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, null)]
    [InlineData(true, "someone-else")]
    [InlineData(false, "someone-else")]
    public async Task should_give_the_reducer_and_the_caller_plain_values(bool byKey, string? erasedSubject)
    {
        _erasedSubject = erasedSubject;

        await Read(byKey);

        ((IDictionary<string, object?>)_received[0].Content)["name"].ShouldEqual("Ada");
        Result.GetProperty("name").GetString().ShouldEqual("Ada");
        Result.GetProperty("age").GetInt32().ShouldEqual(42);
        Result.GetProperty("copy").GetString().ShouldEqual("Ada");
        Result.GetProperty("alias").GetString().ShouldEqual(_plainTextShapedAsCipherText);
        KeyWasCreated().ShouldBeFalse();
    }
}
