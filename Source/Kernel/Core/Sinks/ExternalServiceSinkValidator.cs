// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Validates that a read model can be stored in the external service its sink names.
/// </summary>
public static class ExternalServiceSinkValidator
{
    /// <summary>
    /// Validate what the declaration alone tells: the operations are named and the read model carries no compliance metadata.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/>.</param>
    /// <exception cref="ExternalServiceSinkRefused">Thrown when the read model cannot be stored in an external service.</exception>
    public static void EnsureDeclaration(ReadModelDefinition readModel)
    {
        if (readModel.Sink.ExternalService is not { } configuration) return;

        var identifier = readModel.Identifier.Value;
        if (string.IsNullOrWhiteSpace(configuration.Service.Value)) throw new ExternalServiceSinkRefused(identifier, "no external service is named.");
        if (string.IsNullOrWhiteSpace(configuration.Upsert)) throw new ExternalServiceSinkRefused(identifier, "no upsert operation is named.");

        // The state is read back before it is changed, so a missing read operation would make every change start from nothing.
        if (string.IsNullOrWhiteSpace(configuration.Read)) throw new ExternalServiceSinkRefused(identifier, "state that is changed over time needs a read operation to read the previous state back from the service.");

        // Compliance runs when events are appended; the state is not stored by Chronicle, so protected values would leave it unprotected.
        if (CarriesCompliance(JsonNode.Parse(readModel.GetTargetSchema().ToJson())))
        {
            throw new ExternalServiceSinkRefused(identifier, "a read model that carries compliance metadata cannot be stored outside Chronicle.");
        }
    }

    /// <summary>
    /// Validate the declaration against the external service it names.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/>.</param>
    /// <param name="service">The registered <see cref="ExternalServiceDefinition"/>.</param>
    /// <exception cref="ExternalServiceSinkRefused">Thrown when the service cannot store the read model.</exception>
    public static void EnsureAgainst(ReadModelDefinition readModel, ExternalServiceDefinition service)
    {
        var configuration = readModel.Sink.ExternalService!;
        var identifier = readModel.Identifier.Value;
        if (service.Endpoint.Type is not (ExternalServiceEndpointType.Http or ExternalServiceEndpointType.Grpc))
        {
            throw new ExternalServiceSinkRefused(identifier, $"'{service.Name}' is not an HTTP or gRPC service.");
        }

        if (service.Endpoint.Writes is not { AllowWrites: true } writes)
        {
            throw new ExternalServiceSinkRefused(identifier, $"'{service.Name}' does not allow writes.");
        }

        Ensure(identifier, service, writes, configuration.Upsert, ExternalServiceOperationRole.Upsert);
        if (!string.IsNullOrWhiteSpace(configuration.Remove)) Ensure(identifier, service, writes, configuration.Remove, ExternalServiceOperationRole.Remove);
        if (!string.IsNullOrWhiteSpace(configuration.Read)) Ensure(identifier, service, writes, configuration.Read, ExternalServiceOperationRole.Read);
    }

    static void Ensure(string readModel, ExternalServiceDefinition service, ExternalServiceWrites writes, string name, ExternalServiceOperationRole role)
    {
        if (!writes.Operations.TryGetValue(name, out var operation))
        {
            throw new ExternalServiceSinkRefused(readModel, $"'{service.Name}' has no operation named '{name}'.");
        }

        if (operation.Role != role)
        {
            throw new ExternalServiceSinkRefused(readModel, $"the operation '{name}' of '{service.Name}' is a {operation.Role} operation, not {role}.");
        }

        if (service.Endpoint.Type == ExternalServiceEndpointType.Grpc)
        {
            if (!GrpcCaptureRoute.TryParse(operation.Method, out _))
            {
                throw new ExternalServiceSinkRefused(readModel, $"the method '{operation.Method}' of '{name}' is not a gRPC method like 'package.Service/Method'.");
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(operation.Method) || operation.Method.Any(char.IsWhiteSpace))
        {
            throw new ExternalServiceSinkRefused(readModel, $"the operation '{name}' has no valid HTTP method.");
        }

        if (operation.Route.Contains("://", StringComparison.Ordinal) || operation.Route.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ExternalServiceSinkRefused(readModel, $"the route of '{name}' must be relative to the base address of '{service.Name}'.");
        }

        if (role != ExternalServiceOperationRole.Upsert && !operation.Route.Contains(ExternalServiceOperation.KeyPlaceholder, StringComparison.Ordinal))
        {
            throw new ExternalServiceSinkRefused(readModel, $"the route of '{name}' must contain {ExternalServiceOperation.KeyPlaceholder}, or every instance would share it.");
        }
    }

    static bool CarriesCompliance(JsonNode? node) => node switch
    {
        JsonObject @object => @object.Any(_ => (_.Key == "compliance" && _.Value is JsonArray { Count: > 0 }) || CarriesCompliance(_.Value)),
        JsonArray array => array.Any(CarriesCompliance),
        _ => false
    };
}
