// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// A missing container is created before anything is written to it when times are to be stored as text. Unless the publish
/// is finished first, that empty container hides the rebuilt one.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_read_model_is_used_again_with_times_as_text(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    TimeOfDayFormat _format;
    string? _live;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_make_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");
    [Fact] public void should_leave_no_claimed_collection_behind() => _collections.ShouldNotContain(PromotingName);
    [Fact] public void should_use_the_format_the_rebuilt_collection_holds() => _format.ShouldEqual(TimeOfDayFormat.Date);

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        _format = await CollectionsOfAServer(requested: TimeOfDayFormat.Text).ResolveFormat();
        _live = await VersionIn(LiveName);
        _collections = await CollectionNames();
    }
}
