// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// A server stopped after claiming a first replay that wrote nothing. The claim never becomes the live collection, so using
/// the read model must not wait for it.
/// </summary>
/// <param name="fixture">The <see cref="ReplicaSetMongoDBFixture"/>.</param>
[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_claimed_replay_wrote_nothing_with_times_as_text(ReplicaSetMongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    static readonly TimeSpan _longEnough = TimeSpan.FromSeconds(30);

    TimeOfDayFormat _format;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_create_the_live_collection() => _collections.ShouldContain(LiveName);
    [Fact] public void should_not_put_the_empty_replay_in_place() => _collections.ShouldContain(PromotingName);
    [Fact] public void should_store_times_as_text() => _format.ShouldEqual(TimeOfDayFormat.Text);

    protected override Task Establish() => TextTimeContainer.Create(Database, PromotingName);

    protected override async Task Because()
    {
        _format = await CollectionsOfAServer(requested: TimeOfDayFormat.Text).ResolveFormat().AsTask().WaitAsync(_longEnough);
        _collections = await CollectionNames();
    }
}
