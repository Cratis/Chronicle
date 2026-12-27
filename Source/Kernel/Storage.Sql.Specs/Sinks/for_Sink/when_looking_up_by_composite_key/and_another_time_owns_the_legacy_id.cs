// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

public class and_another_time_owns_the_legacy_id : given.a_composite_key_lookup_table_with_a_time
{
    async Task Establish() => await Write(_halfMinute, "owner");

    async Task Because() => _result = await Lookup(_wholeMinute);

    [Fact] void should_report_the_collision() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.KeyCollision);
    [Fact] void should_not_return_an_instance() => _result.Instance.ShouldBeNull();
}
