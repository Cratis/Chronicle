// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A silo that finds the replay claimed by one that is still working on it must report that the replay is not finished, and must leave the collections alone.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_silo_is_still_promoting(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    /// <summary>
    /// Every silo names its own revert collection.
    /// </summary>
    const string SecondRevertName = "things-revert-second";

    readonly TaskCompletionSource _claimed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<IReadOnlyCollection<GenerationContainerClaim>> _promotion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _error;
    Exception? _firstError;
    Exception? _errorWhenEndedAgain;
    string? _readModel;
    string? _readModelAfterwards;

    [Fact] public void should_not_report_success() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_leave_the_read_model_alone() => _readModel.ShouldEqual("before");
    [Fact] public void should_let_the_other_silo_finish() => _firstError.ShouldBeNull();
    [Fact] public void should_report_success_when_ended_again() => _errorWhenEndedAgain.ShouldBeNull();
    [Fact] public void should_have_promoted_the_replay() => _readModelAfterwards.ShouldEqual("replayed");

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
        _error = await Catch.Exception(() => SecondSilo.EndReplay(ContextRevertingTo(SecondRevertName)));
        _readModel = await VersionIn(ContainerName);
        _promotion.SetResult([]);
        _firstError = await first;
        _errorWhenEndedAgain = await Catch.Exception(() => SecondSilo.EndReplay(ContextRevertingTo(SecondRevertName)));
        _readModelAfterwards = await VersionIn(ContainerName);
    }
}
