// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

public class and_the_next_event_stamps_the_legacy_row_with_a_time : given.a_composite_key_lookup_table_with_a_time
{
    async Task Establish()
    {
        await Write(_halfMinute, "legacy");
        await SetStamp(null);
        await Write(_halfMinute, "updated");
    }

    async Task Because() => _result = await Lookup(_halfMinute);

    [Fact] void should_find_the_instance() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.Found);
    [Fact] void should_return_the_instance() => ((IDictionary<string, object?>)_result.Instance!)["name"].ShouldEqual("updated");
}
