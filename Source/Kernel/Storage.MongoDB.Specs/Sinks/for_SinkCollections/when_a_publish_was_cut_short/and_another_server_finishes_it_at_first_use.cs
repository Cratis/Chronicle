// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// Two servers find the unfinished publish. Only the one that finishes it says so.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_server_finishes_it_at_first_use(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    [Fact] public void should_not_log_that_this_server_finished_it() => LoggedLines().ShouldEqual(0);

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override Task Because()
    {
        LetAnotherServerPublishFirst();
        return SinkOfAServer().EnsureIndexes();
    }
}
