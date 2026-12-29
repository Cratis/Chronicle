// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A silo that finds the replay claimed promotes it after the other silo failed and handed it back.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_silo_hands_the_replay_back(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    /// <summary>
    /// Every silo names its own revert collection.
    /// </summary>
    const string SecondRevertName = "things-revert-second";

    readonly TaskCompletionSource _claimed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<IReadOnlyCollection<GenerationContainerClaim>> _promotion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    string? _readModel;

    [Fact] public void should_have_promoted_the_replay_when_the_second_silo_is_done() => _readModel.ShouldEqual("replayed");

    /// <inheritdoc/>
    protected override IGenerationContainerClaims FirstSiloClaims { get; } = Substitute.For<IGenerationContainerClaims>();

    protected override async Task Establish()
    {
        FirstSiloClaims.For(Arg.Any<string>()).Returns([]);
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await SecondSilo.ResumeReplay(ContextRevertingTo(SecondRevertName));
        await Write(FirstSilo, "replayed");

        // Looked up right before the read model is moved aside, when the replay has already been claimed.
        FirstSiloClaims.For(ContainerName).Returns(_ =>
        {
            _claimed.TrySetResult();
            return _promotion.Task;
        });

        var first = Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));
        await _claimed.Task;
        var second = SecondSilo.EndReplay(ContextRevertingTo(SecondRevertName));
        _promotion.SetException(new TimeoutException());
        await first;
        await second;
        _readModel = await VersionIn(ContainerName);
    }
}
