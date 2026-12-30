// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents the command for registering external services with an event store.
/// </summary>
/// <param name="EventStore">The event store the external services belong to.</param>
/// <param name="ExternalServices">The external services to register.</param>
[Command]
[BelongsTo(WellKnownServices.ExternalServices)]
public record AddExternalServices(
    EventStoreName EventStore,
    IEnumerable<Contracts.ExternalServices.ExternalServiceDefinition> ExternalServices)
{
    /// <summary>
    /// Handles the command by saving each definition into the event store's external service storage.
    /// </summary>
    /// <param name="storage">The <see cref="IStorage"/> holding the definitions.</param>
    /// <param name="secrets">The <see cref="IExternalServiceSecrets"/> encrypting the credentials before they are stored.</param>
    /// <returns>A validation error if an operation header value must be supplied again; otherwise null.</returns>
    public Task<ValidationResult?> Handle(IStorage storage, IExternalServiceSecrets secrets) =>
        storage.GetEventStore(EventStore).ExternalServices.SavePreservingBlankValues(
            ExternalServices.Select(_ => _.ToKernel()),
            nameof(ExternalServices),
            secrets);
}
