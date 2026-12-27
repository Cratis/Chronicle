// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A promotion that has moved the read model aside and then fails must put it back, or there is no read model to continue from.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_last_rename_fails(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    readonly IGenerationContainerClaims _claims = Substitute.For<IGenerationContainerClaims>();
    Exception? _error;
    string? _readModel;
    IReadOnlyList<string> _collections = [];
    string? _afterEndingAgain;

    [Fact] public void should_fail() => _error.ShouldBeOfExactType<TimeoutException>();
    [Fact] public void should_put_the_read_model_back() => _readModel.ShouldEqual("before");
    [Fact] public void should_not_leave_a_revert_collection() => _collections.ShouldNotContain(RevertName);
    [Fact] public void should_hand_the_replay_back() => _collections.ShouldContain(ReplayName);
    [Fact] public void should_promote_the_replay_when_it_is_ended_again() => _afterEndingAgain.ShouldEqual("replayed");

    /// <inheritdoc/>
    protected override IGenerationContainerClaims? FirstSiloClaims => _claims;

    protected override async Task Establish()
    {
        _claims.For(Arg.Any<string>()).Returns([]);
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await Write(FirstSilo, "replayed");

        // The claims of the read model are looked up when it is moved aside and again right before the replay takes its place.
        var lookups = 0;
        _claims.For(ContainerName).Returns(_ => ++lookups == 2
            ? Task.FromException<IReadOnlyCollection<GenerationContainerClaim>>(new TimeoutException())
            : Task.FromResult<IReadOnlyCollection<GenerationContainerClaim>>([]));

        _error = await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));
        _readModel = await VersionIn(ContainerName);
        _collections = await CollectionNames();

        await FirstSilo.EndReplay(ContextRevertingTo(RevertName));
        _afterEndingAgain = await VersionIn(ContainerName);
    }
}
