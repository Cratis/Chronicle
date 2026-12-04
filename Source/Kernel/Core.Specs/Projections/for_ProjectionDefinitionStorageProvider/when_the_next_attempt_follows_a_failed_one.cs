// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

/// <summary>
/// The first Save commits the row and then fails, so the retry sees an equal stored definition but must still write.
/// </summary>
public class when_the_next_attempt_follows_a_failed_one : given.a_skipping_provider
{
    ProjectionDefinition? _row;
    int _saves;
    Exception _firstFailure;

    void Establish()
    {
        _eventStoreStorage.Projections.FindOrDefault(Arg.Any<ProjectionId>()).Returns<ProjectionDefinition?>(_ => _row);
        _eventStoreStorage.Projections.Save(Arg.Any<ProjectionDefinition>()).Returns(call =>
        {
            _row = call.Arg<ProjectionDefinition>();
            _saves++;
            return _saves == 1 ? Task.FromException(new TimeoutException()) : Task.CompletedTask;
        });
    }

    async Task Because()
    {
        _firstFailure = await Catch.Exception(Write);
        await Write();
    }

    [Fact] void should_have_failed_the_first_attempt() => _firstFailure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_not_skip_the_retry_even_though_the_stored_definition_is_equal() => _saves.ShouldEqual(2);
}
