// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_events_lack_the_every_event_key : given.a_pipeline_with_an_every_event_key_from_content
{
    async Task Because()
    {
        await Handle(_valueChanged, 1, ("account", "first"), ("amount", 5));
        await Handle(_valueChanged, 2, ("amount", 5));
        await Handle(_valueChanged, 3, ("account", null), ("amount", 5));
        await Handle(_unrelated, 4);
        await Handle(_valueChanged, 5, ("account", "first"));
    }

    [Fact] void should_only_have_a_row_for_the_key_that_was_present() => _sink.Collection.Keys.ShouldContainOnly("first");
    [Fact] void should_count_the_event_that_only_lacked_the_operand() => RowFor("first")["count"].ShouldEqual(2L);
    [Fact] void should_only_add_the_amount_that_was_present() => RowFor("first")["total"].ShouldEqual(5d);
    [Fact] void should_not_store_futures() => _futures.DidNotReceiveWithAnyArgs().AddFuture(default!);
    [Fact] void should_warn_once_for_each_event_type() => _factoryLogger.Entries.Count(_ => _.Level == LogLevel.Warning).ShouldEqual(2);
    [Fact] void should_name_the_event_types() => new[] { _valueChanged, _unrelated }.All(type => _factoryLogger.Entries.Any(_ => _.Level == LogLevel.Warning && _.Message.Contains(type.Id.Value))).ShouldBeTrue();
    [Fact] void should_not_warn_from_the_pipeline() => _pipelineLogger.Entries.Any(_ => _.Level >= LogLevel.Warning).ShouldBeFalse();
}
