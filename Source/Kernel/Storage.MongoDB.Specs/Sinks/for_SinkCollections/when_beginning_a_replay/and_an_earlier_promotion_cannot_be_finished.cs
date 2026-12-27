// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_beginning_a_replay;

/// <summary>
/// While the read model is missing, the claimed collection of the earlier promotion stays, because it is what tells every silo
/// that the replay cannot be left. Only a new replay that is promoted takes its place.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_an_earlier_promotion_cannot_be_finished(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    readonly IGenerationContainerClaims _claims = Substitute.For<IGenerationContainerClaims>();
    Exception? _beginning;
    Exception? _leavingOnTheSameSilo;
    Exception? _leavingOnTheOtherSilo;
    string? _afterTheNewReplay;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_start_the_new_replay() => _beginning.ShouldBeNull();
    [Fact] public void should_refuse_leaving_it_on_the_same_silo() => _leavingOnTheSameSilo.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_refuse_leaving_it_on_the_other_silo() => _leavingOnTheOtherSilo.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_promote_the_new_replay() => _afterTheNewReplay.ShouldEqual("replayed-again");
    [Fact] public void should_leave_no_claimed_collection_behind() => _collections.ShouldNotContain(PromotingName);

    /// <inheritdoc/>
    protected override IGenerationContainerClaims? FirstSiloClaims => _claims;

    protected override async Task Establish()
    {
        _claims.For(Arg.Any<string>()).Returns([]);
        await SecondSilo.BeginReplay(ContextRevertingTo(RevertName));
        await Write(SecondSilo, "replayed");

        // What the second silo leaves behind when it stops after the first of the two renames.
        await Database.RenameCollectionAsync(ReplayName, PromotingName);
        await Database.RenameCollectionAsync(ContainerName, RevertName);

        _claims.For(ContainerName).Returns(Task.FromException<IReadOnlyCollection<GenerationContainerClaim>>(new TimeoutException()));
        _beginning = await Catch.Exception(() => FirstSilo.BeginReplay(ContextRevertingTo("things-revert-first")));
        _leavingOnTheSameSilo = await Catch.Exception(FirstSilo.EnsureReadModelIsInPlace);
        _leavingOnTheOtherSilo = await Catch.Exception(SecondSilo.EnsureReadModelIsInPlace);

        _claims.For(ContainerName).Returns([]);
        await Write(FirstSilo, "replayed-again");
        await FirstSilo.EndReplay(ContextRevertingTo("things-revert-first"));
        _afterTheNewReplay = await VersionIn(ContainerName);
        _collections = await CollectionNames();
    }
}
