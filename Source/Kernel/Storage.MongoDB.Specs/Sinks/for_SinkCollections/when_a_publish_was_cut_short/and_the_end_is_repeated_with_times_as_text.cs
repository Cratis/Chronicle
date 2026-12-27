// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The live collection holds dates and the rebuilt one text. The first end fails between the renames, so the same sink goes
/// back to the one with dates and then on to the one with text.
/// </summary>
/// <param name="fixture">The <see cref="ReplicaSetMongoDBFixture"/>.</param>
[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_end_is_repeated_with_times_as_text(ReplicaSetMongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    TimeOfDayFormat _before;
    Exception? _error;
    TimeOfDayFormat _afterTheFailure;
    string? _liveAfterTheFailure;
    TimeOfDayFormat _afterwards;
    string? _live;

    [Fact] public void should_find_dates_before_the_end() => _before.ShouldEqual(TimeOfDayFormat.Date);
    [Fact] public void should_fail_the_first_end_on_its_last_rename() => ((MongoCommandException)_error!).CodeName.ShouldEqual("NamespaceNotFound");
    [Fact] public void should_put_the_earlier_read_model_back() => _liveAfterTheFailure.ShouldEqual("before");
    [Fact] public void should_find_dates_again_after_the_failure() => _afterTheFailure.ShouldEqual(TimeOfDayFormat.Date);
    [Fact] public void should_make_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");
    [Fact] public void should_find_text_once_it_is_live() => _afterwards.ShouldEqual(TimeOfDayFormat.Text);

    protected override async Task Establish()
    {
        await Write(LiveName, "before");
        await TextTimeContainer.Create(Database, ReplayName);
        await Database.GetCollection<BsonDocument>(ReplayName).InsertOneAsync(
            new BsonDocument { { "_id", "thing" }, { "version", "replayed" } },
            new InsertOneOptions { BypassDocumentValidation = true });
    }

    protected override async Task Because()
    {
        var collections = CollectionsOfAServer(requested: TimeOfDayFormat.Text);
        await collections.ResumeReplay(Context);
        _before = await collections.ResolvePrimaryFormat(createMissing: false);

        // The claimed collection goes back to its former name right before it would become the live one, which refuses that rename.
        BeforeCommand = command =>
        {
            if (!IsRenameTo(command, LiveName)) return;
            BeforeCommand = _ => { };
            Database.RenameCollection(PromotingName, ReplayName);
        };
        _error = await Catch.Exception(() => collections.EndReplay(Context));
        _afterTheFailure = await collections.ResolveFormat();
        _liveAfterTheFailure = await VersionIn(LiveName);

        await collections.EndReplay(Context);
        _afterwards = await collections.ResolveFormat();
        _live = await VersionIn(LiveName);
    }
}
