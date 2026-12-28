// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_CompositeKeyEncoding.when_checking_legacy_ambiguity;

public class and_a_date_is_written_without_its_era : Specification
{
    bool _result;

    void Because()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("ja-JP").Clone();
            culture.DateTimeFormat.Calendar = new JapaneseCalendar();
            culture.DateTimeFormat.ShortDatePattern = "y/M/d";
            CultureInfo.CurrentCulture = culture;
            _result = CompositeKeyEncoding.IsLegacyIdAmbiguous(new Dictionary<string, object?> { ["a"] = "plain", ["b"] = new DateOnly(2025, 5, 1) });
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact] void should_be_ambiguous() => _result.ShouldBeTrue();
}
