// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_EncryptChangeset.when_performing;

/// <summary>
/// Pins Cratis/Chronicle#4589: subject A owns profile.name, subject B only changes the sibling profile.tick.
/// </summary>
public class and_a_second_subject_changes_a_sibling_nested_property : given.two_subjects_writing_one_read_model
{
    ExpandoObject _protected;
    string _nameBeforeErasure;
    string _nameAfterErasingA;
    string _tickAfterErasingA;

    async Task Because()
    {
        var first = await Process(null, SubjectA, ProjectionOperationType.None, (state, changeset) =>
        {
            Set(state, "profile.name", NameOfA);
            Set(state, "profile.tick", "0");
            changeset.Add(new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference(new PropertyPath("profile.name"), null, NameOfA), new PropertyDifference(new PropertyPath("profile.tick"), null, "0")]));
            return Task.CompletedTask;
        });

        _protected = await Process(first, SubjectB, ProjectionOperationType.None, (state, changeset) =>
        {
            Set(state, "profile.tick", TickOfB);
            changeset.Add(new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference(new PropertyPath("profile.tick"), "0", TickOfB)]));
            return Task.CompletedTask;
        });

        _nameBeforeErasure = await ReleasedValue(_protected, "profile.name");
        await _keyStorage.DeleteFor("test-store", "test-namespace", SubjectA);
        _nameAfterErasingA = await ReleasedValue(_protected, "profile.name");
        _tickAfterErasingA = await ReleasedValue(_protected, "profile.tick");
    }

    [Fact] void should_still_read_the_value_before_any_erasure() => _nameBeforeErasure.ShouldEqual(NameOfA);
    [Fact] void should_blank_the_value_owned_by_the_erased_subject() => _nameAfterErasingA.ShouldEqual(string.Empty);
    [Fact] void should_keep_the_value_written_by_the_other_subject() => _tickAfterErasingA.ShouldEqual(TickOfB);
}
