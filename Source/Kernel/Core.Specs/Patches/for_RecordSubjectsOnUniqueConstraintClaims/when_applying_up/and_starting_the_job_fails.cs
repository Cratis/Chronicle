// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Patches;
using Cratis.Chronicle.Schemas;
using Cratis.Monads;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RecordSubjectsOnUniqueConstraintClaims.when_applying_up;

public class and_starting_the_job_fails : given.a_record_subjects_on_unique_constraint_claims_patch
{
    Exception? _error;

    void Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("UniqueEmail", [new("PersonRegistered", ["Email"])])]));

        var schema = JsonSchema.FromJson("{\"type\":\"object\",\"properties\":{\"email\":{\"type\":\"string\"}}}");
        schema.Properties["email"].ExtensionData = new Dictionary<string, object?>
        {
            [ComplianceJsonSchemaExtensions.ComplianceKey] = new[] { new ComplianceSchemaMetadata("PII", string.Empty) }
        };
        _eventTypesStorage.GetAllGenerationsForEventType(Arg.Is<EventType>(_ => _.Id == "PersonRegistered")).Returns(Task.FromResult<IEnumerable<EventTypeSchema>>(
            [new(new("PersonRegistered", 1), EventTypeOwner.Client, EventTypeSource.Code, schema)]));

        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.AllJobStepsFailedStarting)));
    }

    async Task Because() => _error = await Catch.Exception(_patch.Up);

    [Fact] void should_fail_with_the_reindex_not_admitted() => _error.ShouldBeOfExactType<ConstraintReindexNotAdmitted>();
}
