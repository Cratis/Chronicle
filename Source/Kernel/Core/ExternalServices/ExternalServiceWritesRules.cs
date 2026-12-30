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

    const string SecretNameRule = "A secret name is 1 to 200 letters, digits or - _ . @ :, and can hold {key}, or a part of a composite key, in braces.";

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

    /// <summary>
    /// Gets the stored secrets the operations of a service declare, with the name of the operation and what uses each.
    /// </summary>
    /// <param name="writes">The <see cref="ExternalServiceWrites"/>, if any.</param>
    /// <returns>The operation, what uses the secret and the name of the secret as declared; a name that holds a placeholder is resolved when a request is built.</returns>
    public static IEnumerable<(string Operation, string Use, string Secret)> DeclaredSecrets(ExternalServiceWrites? writes)
    {
        foreach (var (name, operation) in writes?.Operations ?? new Dictionary<string, ExternalServiceOperation>())
        {
            foreach (var (header, secret) in operation.HeaderSecrets ?? new Dictionary<string, string>())
            {
                yield return (name, $"header '{header}'", secret);
            }

            foreach (var (property, secret) in operation.BodySecrets ?? new Dictionary<string, string>())
            {
                yield return (name, $"body value '{property}'", secret);
            }
        }
    }

    /// <summary>
    /// Gets whether a declared secret name holds a placeholder, so which secret it is can only be known when a request is built.
    /// </summary>
    /// <param name="secret">The declared name.</param>
    /// <returns>True when the name holds a placeholder.</returns>
    public static bool HasPlaceholder(string secret) => Concepts.ExternalServices.ExternalServiceOperation.PlaceholdersOf(secret).Count > 0;

    static bool IsSecretReference(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret)) return false;

        // What a placeholder will be replaced with is not known yet, so the name is checked with a stand-in of the characters a name allows.
        var stand = secret;
        foreach (var placeholder in Concepts.ExternalServices.ExternalServiceOperation.PlaceholdersOf(secret))
        {
            stand = stand.Replace($"{{{placeholder}}}", "x", StringComparison.OrdinalIgnoreCase);
        }

        return Secrets.SecretAddress.IsValidName(stand);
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
                yield return $"Operation '{name}' takes the value of '{property}' from an environment variable. Environment values are removed: use a fixed value, or declare a stored secret for the value (body secrets) instead.";
            }
        }

        if (operation.Body is ExternalServiceOperationBody.Empty && (operation.BodyMap?.Count > 0 || operation.BodyOmit?.Count > 0 || operation.BodyValues?.Count > 0 || operation.BodySecrets?.Count > 0))
        {
            yield return $"Operation '{name}' shapes a request body, but it sends no body.";
        }

        foreach (var problem in SecretProblems(name, operation))
        {
            yield return problem;
        }
    }

    static IEnumerable<string> SecretProblems(string name, ExternalServiceOperation operation)
    {
        foreach (var (header, secret) in operation.HeaderSecrets ?? new Dictionary<string, string>())
        {
            if (string.IsNullOrWhiteSpace(header))
            {
                yield return $"Operation '{name}' names a secret for a header without a name.";
            }
            else if (operation.Headers?.Keys.Any(_ => string.Equals(_, header, StringComparison.OrdinalIgnoreCase)) == true)
            {
                yield return $"Operation '{name}' gives the header '{header}' both a fixed value and a stored secret.";
            }

            if (!IsSecretReference(secret))
            {
                yield return $"Operation '{name}' takes the header '{header}' from the secret '{secret}', which is not a valid secret name. {SecretNameRule}";
            }
        }

        foreach (var (property, secret) in operation.BodySecrets ?? new Dictionary<string, string>())
        {
            if (string.IsNullOrWhiteSpace(property))
            {
                yield return $"Operation '{name}' names a secret for a body value without a name.";
            }
            else if (operation.BodyValues?.Keys.Any(_ => string.Equals(_, property, StringComparison.OrdinalIgnoreCase)) == true)
            {
                yield return $"Operation '{name}' gives the body value '{property}' both a fixed value and a stored secret.";
            }

            if (!IsSecretReference(secret))
            {
                yield return $"Operation '{name}' takes the body value '{property}' from the secret '{secret}', which is not a valid secret name. {SecretNameRule}";
            }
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

        if (operation.HeaderSecrets?.Count > 0 || operation.BodySecrets?.Count > 0)
        {
            yield return $"Operation '{name}' declares stored secrets, which only an HTTP operation can use.";
        }

        if (!string.IsNullOrEmpty(operation.Route))
        {
            yield return $"Operation '{name}' sets a route, but the service is a gRPC service.";
        }
    }
}
