// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_CompositeKeyEncoding.when_checking_legacy_ambiguity;

public class and_all_parts_have_text_that_keeps_their_value : Specification
{
    bool _result;

    void Because() => _result = CompositeKeyEncoding.IsLegacyIdAmbiguous(new Dictionary<string, object?> { ["a"] = new TimeSpan(0, 23, 59, 30, 120), ["b"] = 1.5d, ["c"] = 1.5f, ["d"] = 1.50m, ["e"] = true, ["f"] = new DateOnly(2026, 2, 1) });

    [Fact] void should_not_be_ambiguous() => _result.ShouldBeFalse();
}
