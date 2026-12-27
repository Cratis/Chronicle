// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// In a first replay there is no read model to move aside. Every silo has its own revert name, so a second silo could
/// otherwise move away what the first has just promoted.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_every_silo_ends_the_first_replay_at_once(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    IReadOnlyList<string> _collections = [];
    Exception? _error;
    string? _promoted;

    [Fact] public void should_not_fail_on_any_silo() => _error.ShouldBeNull();
    [Fact] public void should_promote_the_replay() => _promoted.ShouldEqual("replayed");
    [Fact] public void should_leave_no_replay_collection_behind() => _collections.ShouldNotContain(ReplayName);
    [Fact] public void should_leave_no_claimed_collection_behind() => _collections.ShouldNotContain(PromotingName);
    [Fact] public void should_not_move_the_promoted_replay_aside() => _collections.Any(name => name.StartsWith("things-", StringComparison.Ordinal)).ShouldBeFalse();

    protected override async Task Establish()
    {
        await Database.DropCollectionAsync(ContainerName);
        await Task.WhenAll(FirstSilo.BeginReplay(ContextRevertingTo("things-first")), SecondSilo.BeginReplay(ContextRevertingTo("things-second")));
        await Write(FirstSilo, "replayed");

        _error = await Catch.Exception(() => Task.WhenAll(
            FirstSilo.EndReplay(ContextRevertingTo("things-first")),
            SecondSilo.EndReplay(ContextRevertingTo("things-second"))));
        _collections = await CollectionNames();
        _promoted = await VersionIn(ContainerName);
    }
}
