// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_DatabaseDrop;

public class when_every_attempt_times_out : given.a_database_drop
{
    async Task Because() => _exception = await Catch.Exception(() => _drop.Run(Name, [Fails(new TimeoutException()), Fails(new TimeoutException())]));

    [Fact] void should_fail() => _exception.ShouldBeOfExactType<SpecDatabaseNotDropped>();
    [Fact] void should_name_the_database() => _exception!.Message.ShouldContain(Name);
    [Fact] void should_name_what_blocks_it() => _exception!.Message.ShouldContain(Blocker);
    [Fact] void should_stop_after_the_last_attempt() => _attempts.ShouldEqual(2);
}
