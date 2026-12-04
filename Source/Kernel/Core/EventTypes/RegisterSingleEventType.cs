// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Represents the command for registering one event type.
/// </summary>
/// <param name="EventStore">The event store to register into.</param>
/// <param name="Type">The event type to register.</param>
[Command]
[BelongsTo(WellKnownServices.EventTypes)]
public record RegisterSingleEventType(EventStoreName EventStore, Contracts.Events.EventTypeRegistration Type)
{
    /// <summary>
    /// Handles the command by writing the registration and evicting the cache when it changed anything.
    /// </summary>
    /// <param name="storage">The <see cref="IStorage"/> holding the event types.</param>
    /// <param name="eventTypesCacheClient">Client for evicting the event type cache on every silo.</param>
    /// <param name="patternCapture">The <see cref="IPatternCapture"/> to keep observing every registered event type.</param>
    /// <param name="telemetry">The optional registration metrics recorder.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="EventTypeSchemaChanged">Thrown when a registered generation has a different schema.</exception>
    public async Task Handle(IStorage storage, IEventTypesCacheClient eventTypesCacheClient, IPatternCapture patternCapture, IRegistrationTelemetry? telemetry = null)
    {
        using var duration = RegistrationTelemetry.StartDuration(telemetry, RegistrationKind.EventTypes);
        telemetry?.Received(RegistrationKind.EventTypes, 1);
        var outcome = KernelRegistrationOutcome.Failed;
        try
        {
            EventType chronicleType;
            JsonSchema schema;
            using (RegistrationTelemetry.StartPhase(telemetry, RegistrationKind.EventTypes, RegistrationTelemetry.PhaseName.Validating))
            {
                chronicleType = Type.Type.ToChronicle();
                schema = await JsonSchema.FromJsonAsync(Type.Schema);
                schema.EnsureComplianceMetadata();
            }

            using var applying = RegistrationTelemetry.StartPhase(telemetry, RegistrationKind.EventTypes, RegistrationTelemetry.PhaseName.Applying);
            var result = await storage.GetEventStore(EventStore).EventTypes.RegisterIfAbsent(new EventTypeToRegister(
                new EventTypeDefinition(
                    chronicleType.Id,
                    (Concepts.Events.EventTypeOwner)(int)Type.Owner,
                    chronicleType.Tombstone,
                    [new EventTypeGenerationDefinition(chronicleType.Generation, schema)],
                    []),
                (Concepts.Events.EventTypeSource)(int)Type.Source,
                (Concepts.Events.EventTypeVisibility)(int)Type.Visibility,
                Type.EventStore ?? string.Empty));

            if (result.Conflict is { } conflict)
            {
                outcome = KernelRegistrationOutcome.Refused;
                throw new EventTypeSchemaChanged(chronicleType.Id, conflict);
            }

            if (result.Changed)
            {
                await eventTypesCacheClient.Invalidate(EventStore, chronicleType.Id);
                await patternCapture.SubscribeAcrossNamespaces(EventStore);
            }

            outcome = result.Changed ? KernelRegistrationOutcome.Applied : KernelRegistrationOutcome.Unchanged;
        }
        finally
        {
            telemetry?.Outcome(RegistrationKind.EventTypes, outcome);
        }
    }
}
