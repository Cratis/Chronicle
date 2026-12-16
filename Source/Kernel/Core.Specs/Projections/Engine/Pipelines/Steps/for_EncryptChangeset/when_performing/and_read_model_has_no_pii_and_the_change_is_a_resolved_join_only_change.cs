// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_EncryptChangeset.when_performing;

public class and_read_model_has_no_pii_and_the_change_is_a_resolved_join_only_change : given.all_dependencies
{
    ProjectionEventContext _context;

    void Establish()
    {
        _context = CreateContext(EventSourceIdValue) with { OperationType = ProjectionOperationType.Join };
        _context.Changeset.Add(new ResolvedJoin(
            _context.Changeset.CurrentState,
            EventSourceIdValue,
            new PropertyPath("childId"),
            ArrayIndexers.NoIndexers,
            new List<Change>
            {
                new PropertiesChanged<ExpandoObject>(
                    _context.Changeset.CurrentState,
                    [new PropertyDifference(new PropertyPath("name"), null, "value")])
            }));
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_write_the_root_level_subject() => _context.Changeset.Changes
        .OfType<PropertiesChanged<ExpandoObject>>()
        .SelectMany(_ => _.Differences)
        .ShouldContain(_ => _.PropertyPath == WellKnownProperties.Subject);

    [Fact] void should_keep_the_resolved_join_change() => _context.Changeset.Changes.OfType<ResolvedJoin>().ShouldNotBeEmpty();
}
