// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Sequences;
using Cratis.Chronicle.Storage;
using FluentValidation;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Validates a generation backfill re-run against the event store, namespace and outstanding jobs.
/// </summary>
internal class RerunEventTypeGenerationBackfillValidator : CommandValidator<RerunEventTypeGenerationBackfill>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RerunEventTypeGenerationBackfillValidator"/> class.
    /// </summary>
    /// <param name="storage">The storage holding event types and namespaces.</param>
    public RerunEventTypeGenerationBackfillValidator(IStorage storage)
    {
        RuleFor(command => command.EventStore).NotEmpty().WithMessage("Event store name is required.");
        RuleFor(command => command.EventStore).NotSystemEventStore();
        RuleFor(command => command.EventStore).NoKeySeparator();
        RuleFor(command => command.Namespace).NotEmpty().WithMessage("Namespace name is required.");
        RuleFor(command => command.EventTypeId).NotEmpty().WithMessage("Event type identifier is required.");
        RuleFor(command => command).CustomAsync(async (command, context, _) =>
        {
            if (string.IsNullOrEmpty(command.EventStore?.Value) || string.IsNullOrEmpty(command.Namespace?.Value) || string.IsNullOrEmpty(command.EventTypeId?.Value)) return;

            // Reading a store that does not exist can create it, so confirm it exists before anything else touches it.
            if (!await storage.HasEventStore(command.EventStore))
            {
                context.AddFailure(nameof(command.EventStore), "Event store does not exist.");
                return;
            }

            var store = storage.GetEventStore(command.EventStore);
            if (!await store.EventTypes.HasFor(command.EventTypeId))
            {
                context.AddFailure(nameof(command.EventTypeId), "Event type is not registered in this event store.");
                return;
            }

            if (command.Namespace != EventStoreNamespaceName.Default && !await store.Namespaces.IsListed(command.Namespace))
            {
                context.AddFailure(nameof(command.Namespace), "Namespace does not exist in this event store.");
                return;
            }

            // Read the job storage directly: the jobs manager turns a lookup failure into an empty list, which would let a duplicate start.
            var lookup = await store.GetNamespace(command.Namespace).Jobs.GetOutstandingJobs();
            if (!lookup.TryGetResult(out var outstanding))
            {
                context.AddFailure(nameof(command.EventTypeId), "Outstanding jobs could not be read, so a duplicate backfill cannot be ruled out. Try again.");
                return;
            }

            var existing = outstanding.FirstOrDefault(job =>
                (job.Request is BackfillEventTypeGenerationsRequest backfill && backfill.EventTypeId == command.EventTypeId) ||
                (job.Request is MigrateExistingEventsForTypeRequest legacy && legacy.EventTypeId == command.EventTypeId));
            if (existing is not null)
            {
                context.AddFailure(
                    nameof(command.EventTypeId),
                    $"A generation backfill for this event type is already outstanding in this namespace (job {existing.Id}, status {existing.Status}). Wait for it to finish, or resume, stop or delete it, before running it again.");
            }
        });
    }
}
