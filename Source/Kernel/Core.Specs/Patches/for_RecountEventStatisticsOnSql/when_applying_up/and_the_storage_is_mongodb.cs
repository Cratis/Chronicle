// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RecountEventStatisticsOnSql.when_applying_up;

public class and_the_storage_is_mongodb : given.a_recount_patch
{
    protected override string StorageType => "mongodb";

    async Task Because() => await _patch.Up();

    [Fact] void should_not_register_anything() => _kernelProjections.DidNotReceive().DiscoverAndRegister(Arg.Any<EventStoreName>());
    [Fact] void should_not_replay_anything() => _observer.DidNotReceive().Replay();
}
