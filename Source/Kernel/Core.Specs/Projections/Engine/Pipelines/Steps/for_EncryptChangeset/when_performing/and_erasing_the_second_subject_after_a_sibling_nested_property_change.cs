// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_EncryptChangeset.when_performing;

/// <summary>
/// Pins Cratis/Chronicle#4589, the inverse leak: erasing B must not blank profile.name that A owns.
/// </summary>
public class and_erasing_the_second_subject_after_a_sibling_nested_property_change : given.two_subjects_writing_one_read_model
{
    string _nameAfterErasingB;
    string _tickAfterErasingB;

    async Task Because()
    {
        var first = await Process(null, SubjectA, ProjectionOperationType.None, (state, changeset) =>
        {
            Set(state, "profile.name", NameOfA);
            Set(state, "profile.tick", "0");
            changeset.Add(new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference(new PropertyPath("profile.name"), null, NameOfA), new PropertyDifference(new PropertyPath("profile.tick"), null, "0")]));
            return Task.CompletedTask;
        });

        var second = await Process(first, SubjectB, ProjectionOperationType.None, (state, changeset) =>
        {
            Set(state, "profile.tick", TickOfB);
            changeset.Add(new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference(new PropertyPath("profile.tick"), "0", TickOfB)]));
            return Task.CompletedTask;
        });

        await _keyStorage.DeleteFor("test-store", "test-namespace", SubjectB);
        _nameAfterErasingB = await ReleasedValue(second, "profile.name");
        _tickAfterErasingB = await ReleasedValue(second, "profile.tick");
    }

    [Fact] void should_keep_the_value_owned_by_the_other_subject() => _nameAfterErasingB.ShouldEqual(NameOfA);
    [Fact] void should_blank_the_value_written_by_the_erased_subject() => _tickAfterErasingB.ShouldEqual(string.Empty);
}
