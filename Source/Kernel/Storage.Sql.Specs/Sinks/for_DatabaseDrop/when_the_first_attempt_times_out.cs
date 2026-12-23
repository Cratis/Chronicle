// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_DatabaseDrop;

public class when_the_first_attempt_times_out : given.a_database_drop
{
    async Task Because() => _exception = await Catch.Exception(() => _drop.Run(Name, [Fails(new TimeoutException()), Succeeds(), Succeeds()]));

    [Fact] void should_not_fail() => _exception.ShouldBeNull();
    [Fact] void should_try_once_more() => _attempts.ShouldEqual(2);
}
