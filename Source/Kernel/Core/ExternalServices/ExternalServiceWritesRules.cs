// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Holds the rules for the write operations of an external service.
/// </summary>
public static class ExternalServiceWritesRules
{
    const string KeyPlaceholder = "{key}";

    static readonly HashSet<string> _httpMethods = ["GET", "PUT", "POST", "PATCH", "DELETE"];

    /// <summary>
    /// Finds what is wrong with the write operations of an external service.
    /// </summary>
    /// <param name="type">The <see cref="ExternalServiceEndpointType"/> of the service.</param>
    /// <param name="writes">The <see cref="ExternalServiceWrites"/>, if any.</param>
    /// <returns>The problems, empty when the operations are usable.</returns>
    public static IEnumerable<string> Problems(ExternalServiceEndpointType type, ExternalServiceWrites? writes)
    {
        if (writes is null) yield break;

        var operations = writes.Operations ?? new Dictionary<string, ExternalServiceOperation>();
        if (type is not (ExternalServiceEndpointType.Http or ExternalServiceEndpointType.Grpc))
        {
            if (writes.AllowWrites || operations.Count > 0)
            {
                yield return "Only an HTTP or gRPC external service can be written to.";
            }

            yield break;
        }

        foreach (var (name, operation) in operations)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                yield return "An operation needs a name.";
                continue;
            }

            if (!Enum.IsDefined(operation.Role))
            {
                yield return $"The role of operation '{name}' is not known.";
            }

            foreach (var problem in type == ExternalServiceEndpointType.Http ? HttpProblems(name, operation) : GrpcProblems(name, operation))
            {
                yield return problem;
            }
        }
    }

    static IEnumerable<string> HttpProblems(string name, ExternalServiceOperation operation)
    {
        if (!_httpMethods.Contains(operation.Method?.Trim().ToUpperInvariant() ?? string.Empty))
        {
            yield return $"The method of operation '{name}' must be an HTTP verb.";
        }

        if (string.IsNullOrWhiteSpace(operation.Route) || Concepts.ExternalServices.ExternalServiceOperation.PlaceholdersOf(operation.Route).Count == 0)
        {
            yield return $"The route of operation '{name}' must contain '{KeyPlaceholder}', or a placeholder such as '{{group}}' for a part of the key, where the instance goes.";
        }

        if (operation.Route?.Contains("://", StringComparison.Ordinal) == true || operation.Route?.StartsWith("//", StringComparison.Ordinal) == true)
        {
            yield return $"The route of operation '{name}' must be relative to the base address of the service.";
        }

        if (!string.IsNullOrEmpty(operation.KeyField) || !string.IsNullOrEmpty(operation.BodyField))
        {
            yield return $"Operation '{name}' sets a gRPC field, but the service is an HTTP service.";
        }

        foreach (var (property, value) in operation.BodyValues ?? new Dictionary<string, string>())
        {
            if (Concepts.ExternalServices.ExternalServiceOperation.IsEnvironmentValue(value))
            {
                yield return $"Operation '{name}' takes the value of '{property}' from an environment variable. Environment values are removed: use a fixed value, or the stored secret reference once it is available.";
            }
        }

        if (operation.Body is ExternalServiceOperationBody.Empty && (operation.BodyMap?.Count > 0 || operation.BodyOmit?.Count > 0 || operation.BodyValues?.Count > 0))
        {
            yield return $"Operation '{name}' shapes a request body, but it sends no body.";
        }
    }

    static IEnumerable<string> GrpcProblems(string name, ExternalServiceOperation operation)
    {
        var method = operation.Method ?? string.Empty;
        var slash = method.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0 || slash == method.Length - 1 || method.IndexOf('/', slash + 1) >= 0)
        {
            yield return $"The method of operation '{name}' must be 'package.Service/Method'.";
        }

        if (string.IsNullOrWhiteSpace(operation.KeyField))
        {
            yield return $"Operation '{name}' needs the request field the key of the instance goes in.";
        }

        if (!string.IsNullOrEmpty(operation.Route))
        {
            yield return $"Operation '{name}' sets a route, but the service is a gRPC service.";
        }
    }
}
