// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

public class and_the_legacy_row_is_for_the_whole_minute : given.a_composite_key_lookup_table_with_a_time
{
    async Task Establish()
    {
        await Write(_wholeMinute, "legacy");
        await SetStamp(null);
    }

    async Task Because() => _result = await Lookup(_halfMinute);

    [Fact] void should_report_ambiguity() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.AmbiguousLegacyKey);
    [Fact] void should_not_return_an_instance() => _result.Instance.ShouldBeNull();
}
