// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_EncryptChangeset.when_performing;

public class and_nested_subjects_are_recorded : given.two_subjects_writing_one_read_model
{
    static readonly Dictionary<string, string> _mixed = new() { ["profile"] = SubjectB, ["profile/name"] = SubjectA, ["profile/tick"] = SubjectB };

    [Fact]
    async Task should_record_the_owner_of_every_nested_value_once_a_second_subject_writes() =>
        SubjectsOf(await Write(await WriteBoth(), SubjectB, "tick")).ShouldContainOnly(_mixed);

    [Fact]
    async Task should_record_nothing_for_one_owner() =>
        SubjectsOf(await Write(await WriteBoth(), SubjectA, "tick")).ShouldBeEmpty();

    [Fact]
    async Task should_keep_the_other_owner_when_the_document_subject_writes_to_a_top_level_owner()
    {
        var stored = await WriteBoth();
        ((IDictionary<string, object?>)stored)[WellKnownProperties.Subjects] = ReadModelSubjects.ToExpandoObject(new Dictionary<string, string> { ["profile"] = SubjectB });

        SubjectsOf(await Write(stored, SubjectA, "name")).ShouldContainOnly(new Dictionary<string, string> { ["profile/name"] = SubjectA, ["profile/tick"] = SubjectB });
    }

    [Fact]
    async Task should_not_introduce_nested_subjects_while_an_older_silo_runs()
    {
        var stored = await WriteBoth();
        RunAnOlderSilo();

        SubjectsOf(await Write(stored, SubjectB, "tick")).ShouldContainOnly(new Dictionary<string, string> { ["profile"] = SubjectB });
    }

    [Fact]
    async Task should_keep_nested_subjects_that_are_present_while_an_older_silo_runs()
    {
        var stored = await Write(await WriteBoth(), SubjectB, "tick");
        RunAnOlderSilo();

        SubjectsOf(await Write(stored, SubjectA, "tick")).ShouldContainOnly(new Dictionary<string, string> { ["profile/name"] = SubjectA, ["profile/tick"] = SubjectA });
    }

    [Fact]
    async Task should_keep_the_sibling_of_a_value_a_resolved_join_changes()
    {
        var stored = await Join(await WriteBoth(), SubjectA, ProjectionOperationType.None);
        SubjectsOf(stored).ShouldContainOnly(new Dictionary<string, string> { ["profile"] = SubjectB, ["profile/name"] = SubjectB, ["profile/tick"] = SubjectA });

        await _keyStorage.DeleteFor("test-store", "test-namespace", SubjectB);
        (await ReleasedValue(stored, "profile.tick")).ShouldEqual("0");
    }

    [Fact]
    async Task should_not_guess_an_owner_for_a_join_without_a_stored_document() =>
        SubjectsOf(await Join(null, SubjectA, ProjectionOperationType.Join)).ShouldContainOnly(new Dictionary<string, string> { ["profile"] = SubjectB });

    static Dictionary<string, string> SubjectsOf(ExpandoObject state) =>
        ReadModelSubjects.From(((IDictionary<string, object?>)state).TryGetValue(WellKnownProperties.Subjects, out var subjects) ? subjects : null);

    void RunAnOlderSilo() =>
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.NestedReadModelSubjects, 1), (ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));

    Task<ExpandoObject> WriteBoth() => Process(null, SubjectA, ProjectionOperationType.None, (state, changeset) =>
    {
        Set(state, "profile.name", NameOfA);
        Set(state, "profile.tick", "0");
        changeset.Add(new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference("profile.name", null, NameOfA), new PropertyDifference("profile.tick", null, "0")]));
        return Task.CompletedTask;
    });

    Task<ExpandoObject> Write(ExpandoObject stored, string subject, string property) => Process(stored, subject, ProjectionOperationType.None, (state, changeset) =>
    {
        Set(state, $"profile.{property}", "changed");
        changeset.Add(new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference($"profile.{property}", null, "changed")]));
        return Task.CompletedTask;
    });

    Task<ExpandoObject> Join(ExpandoObject? stored, string subject, ProjectionOperationType operation) => Process(stored, subject, operation, (state, changeset) =>
    {
        Set(state, "profile.name", "joined");
        var source = changeset.Incoming with { Context = changeset.Incoming.Context with { Subject = (Subject)SubjectB } };
        changeset.Add(new ResolvedJoin(
            state,
            "joined-event-source",
            PropertyPath.Root,
            ArrayIndexers.NoIndexers,
            [new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference("profile.name", null, "joined")])],
            source));
        return Task.CompletedTask;
    });
}
