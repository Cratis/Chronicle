// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

/// <summary>
/// Uses a store that really removes and restores its row, so the outcome is judged by the stored state.
/// </summary>
public class when_a_stored_row_is_deleted_between_registrations : given.a_skipping_provider
{
    ProjectionDefinition? _row;
    ProjectionDefinition? _rowAfterTheSkippedWrite;
    bool _deleteAfterRead;

    void Establish()
    {
        _row = _firstDefinition with { };
        var projections = _eventStoreStorage.Projections;
        projections.FindOrDefault(Arg.Any<ProjectionId>()).Returns<ProjectionDefinition?>(_ =>
        {
            var read = _row;
            if (_deleteAfterRead)
            {
                _row = null;
            }

            return read;
        });
        projections.Save(Arg.Any<ProjectionDefinition>()).Returns(call =>
        {
            _row = call.Arg<ProjectionDefinition>();
            return Task.CompletedTask;
        });
    }

    async Task Because()
    {
        _deleteAfterRead = true;
        await Write();
        _rowAfterTheSkippedWrite = _row;
        _deleteAfterRead = false;
        await Write();
    }

    [Fact] void should_not_restore_a_row_deleted_after_the_read() => _rowAfterTheSkippedWrite.ShouldBeNull();
    [Fact] void should_write_it_again_at_the_next_registration() => _row.ShouldEqual(_firstDefinition);
}
