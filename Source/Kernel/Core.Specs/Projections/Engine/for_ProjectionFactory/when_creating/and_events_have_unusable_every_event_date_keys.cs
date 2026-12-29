// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_events_have_unusable_every_event_date_keys : given.a_pipeline_with_an_every_event_key_from_content
{
    static readonly DateOnly _first = new(2026, 12, 29);
    static readonly DateOnly _second = new(2026, 12, 30);

    protected override string KeyFormat => "date";

    async Task Because()
    {
        await Handle(_valueChanged, 1, ("account", _first.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)), ("amount", 5));
        await Handle(_valueChanged, 2, ("account", "not-a-date"), ("amount", 5));
        await Handle(_valueChanged, 3, ("account", string.Empty), ("amount", 5));
        await Handle(_valueChanged, 4, ("account", null), ("amount", 5));
        await Handle(_valueChanged, 5, ("account", _second.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)), ("amount", 5));
    }

    [Fact] void should_only_write_rows_for_the_two_valid_dates() => _sink.Collection.Keys.ShouldContainOnly(_first, _second);
}
