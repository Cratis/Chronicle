// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A silo that finds the read model moved aside, and nobody putting the replayed one in its place, does the rename that is left.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_silo_stopped_between_the_renames(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";
    const string SecondRevertName = "things-revert-second";

    string? _readModel;
    string? _reverted;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_put_the_replayed_read_model_in_place() => _readModel.ShouldEqual("replayed");
    [Fact] public void should_keep_the_earlier_read_model() => _reverted.ShouldEqual("before");
    [Fact] public void should_not_move_anything_aside_itself() => _collections.ShouldNotContain(SecondRevertName);

    protected override async Task Establish()
    {
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await SecondSilo.ResumeReplay(ContextRevertingTo(SecondRevertName));
        await Write(FirstSilo, "replayed");

        // What the first silo leaves behind when it stops after the first of the two renames.
        await Database.RenameCollectionAsync(ReplayName, FirstSilo.PromotingCollectionName);
        await Database.RenameCollectionAsync(ContainerName, RevertName);

        await SecondSilo.EndReplay(ContextRevertingTo(SecondRevertName));
        _readModel = await VersionIn(ContainerName);
        _reverted = await VersionIn(RevertName);
        _collections = await CollectionNames();
    }
}
