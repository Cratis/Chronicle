// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_beginning_a_replay;

/// <summary>
/// The replayed read model that an unfinished promotion left behind is the only complete one, so it is put in place before a new
/// replay starts. The new replay can then fail without leaving the observer with no read model.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_an_earlier_promotion_stopped_between_the_renames(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    string? _readModel;
    string? _shadow;
    Exception? _leaving;

    [Fact] public void should_put_the_replayed_read_model_in_place() => _readModel.ShouldEqual("replayed");
    [Fact] public void should_start_the_new_replay_empty() => _shadow.ShouldBeNull();
    [Fact] public void should_allow_leaving_the_new_replay() => _leaving.ShouldBeNull();

    protected override async Task Establish()
    {
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await Write(FirstSilo, "replayed");

        // What the first silo leaves behind when it stops after the first of the two renames.
        await Database.RenameCollectionAsync(ReplayName, PromotingName);
        await Database.RenameCollectionAsync(ContainerName, RevertName);

        await SecondSilo.BeginReplay(ContextRevertingTo("things-revert-second"));
        _readModel = await VersionIn(ContainerName);
        _shadow = await VersionIn(ReplayName);
        _leaving = await Catch.Exception(SecondSilo.EnsureReadModelIsInPlace);
    }
}
