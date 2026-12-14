// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends.for_ScheduledAppendsStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_two_workers_claim(ReplicaSetMongoDBFixture fixture) : given.a_scheduled_appends_storage(fixture)
{
    bool[] _claims;

    async Task Establish() => await NewStorage().Schedule(Schedule());

    async Task Because()
    {
        var read = (await NewStorage().Get("log", "trial:1"))!;
        _claims = await Task.WhenAll(
            Task.Run(() => NewStorage().TryClaim(read, _now, _now.AddMinutes(1))),
            Task.Run(() => NewStorage().TryClaim(read, _now, _now.AddMinutes(1))));
    }

    [Fact] void should_let_only_one_claim_it() => _claims.Count(_ => _).ShouldEqual(1);
}
