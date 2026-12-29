// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Storage.Sinks.for_CompositeKeyEncoding.when_checking_legacy_ambiguity;

public class and_a_date_is_written_with_the_invariant_culture : Specification
{
    bool _result;

    void Because()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            _result = CompositeKeyEncoding.IsLegacyIdAmbiguous(new Dictionary<string, object?> { ["a"] = "plain", ["b"] = new DateOnly(2025, 5, 1) });
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact] void should_not_be_ambiguous() => _result.ShouldBeFalse();
}
