// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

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
        foreach (var target in configuration.Targets)
        {
            if (string.IsNullOrWhiteSpace(target.Service.Value)) throw new ExternalServiceSinkRefused(identifier, "no external service is named.");
            if (string.IsNullOrWhiteSpace(target.Upsert)) throw new ExternalServiceSinkRefused(identifier, $"no upsert operation is named for '{target.Service}'.");
            if (string.IsNullOrWhiteSpace(target.Read)) throw new ExternalServiceSinkRefused(identifier, $"state that is changed over time needs a read operation to read the previous state back from '{target.Service}'.");
        }

        var services = configuration.Targets.Select(_ => _.Service.Value).ToArray();
        if (services.Length != services.Distinct(StringComparer.Ordinal).Count())
        {
            throw new ExternalServiceSinkRefused(identifier, "the same external service is named more than once; the order of the services cannot say what comes first for one service.");
        }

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
    public static void EnsureAgainst(ReadModelDefinition readModel, ExternalServiceDefinition service) =>
        EnsureAgainst(readModel, service, readModel.Sink.ExternalService!.Targets[0]);

    /// <summary>
    /// Refuses a service that cannot store the read model through the operations a target names.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> stored in the service.</param>
    /// <param name="service">The <see cref="ExternalServiceDefinition"/> of the service.</param>
    /// <param name="configuration">The <see cref="ExternalServiceSinkTarget"/> that names the service and its operations.</param>
    /// <exception cref="ExternalServiceSinkRefused">Thrown when the service cannot store the read model.</exception>
    public static void EnsureAgainst(ReadModelDefinition readModel, ExternalServiceDefinition service, ExternalServiceSinkTarget configuration)
    {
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

        // Replay is a policy that can only narrow what the operations allow; stated as allowed, it cannot widen it.
        if (readModel.Sink.ExternalService?.Replay == ExternalServiceReplay.Allowed)
        {
            EnsureIdempotent(identifier, service, writes, configuration.Upsert);
            if (!string.IsNullOrWhiteSpace(configuration.Remove)) EnsureIdempotent(identifier, service, writes, configuration.Remove);
        }
    }

    static string DescribeUnstated(ExternalServiceDefinition service, ExternalServiceOperation operation) =>
        service.Endpoint.Type == ExternalServiceEndpointType.Grpc
            ? "has no idempotency stated, so a gRPC write is not idempotent"
            : $"is a {operation.Method} and a {operation.Method} is not idempotent unless declared so";

    static void EnsureIdempotent(string readModel, ExternalServiceDefinition service, ExternalServiceWrites writes, string name)
    {
        var operation = writes.Operations[name];
        if (operation.IsIdempotent(service.Endpoint.Type)) return;

        var stated = operation.Idempotency == ExternalServiceOperationIdempotency.NotIdempotent
            ? "is declared not idempotent"
            : DescribeUnstated(service, operation);
        throw new ExternalServiceSinkRefused(
            readModel,
            $"replay is allowed, but the {operation.Role} operation '{name}' of '{service.Name}' {stated}, so a replay could repeat its effect. Declare the operation idempotent if the service honors the idempotency key (or the write is naturally repeatable), or declare replay none.");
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

        if (role != ExternalServiceOperationRole.Upsert && ExternalServiceOperation.PlaceholdersOf(operation.Route).Count == 0)
        {
            throw new ExternalServiceSinkRefused(readModel, $"the route of '{name}' must contain {ExternalServiceOperation.KeyPlaceholder}, or a placeholder for a part of the key, or every instance would share it.");
        }
    }

    static bool CarriesCompliance(JsonNode? node) => node switch
    {
        JsonObject @object => @object.Any(_ => (_.Key == "compliance" && _.Value is JsonArray { Count: > 0 }) || CarriesCompliance(_.Value)),
        JsonArray array => array.Any(CarriesCompliance),
        _ => false
    };
}
