// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Validation;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Storage.ExternalServices;
using AuthorizationType = Cratis.Chronicle.Contracts.Security.AuthorizationType;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Provides extension methods for converting between Kernel and contract external service representations.
/// </summary>
public static class ExternalServiceConverters
{
    /// <summary>
    /// Converts a contract external service definition to a Kernel <see cref="ExternalServiceDefinition"/>.
    /// </summary>
    /// <param name="definition">The contract external service definition.</param>
    /// <returns>The Kernel external service definition.</returns>
    public static ExternalServiceDefinition ToKernel(this Contracts.ExternalServices.ExternalServiceDefinition definition) =>
        new(
            new ExternalServiceId(definition.Id),
            new ExternalServiceName(definition.Name),
            definition.Endpoint.ToKernel());

    /// <summary>
    /// Converts a Kernel <see cref="ExternalServiceDefinition"/> to a contract external service definition.
    /// </summary>
    /// <param name="definition">The Kernel external service definition.</param>
    /// <returns>The contract external service definition.</returns>
    public static Contracts.ExternalServices.ExternalServiceDefinition ToContract(this ExternalServiceDefinition definition) =>
        new()
        {
            Id = definition.Id,
            Name = definition.Name,
            Endpoint = definition.Endpoint.ToContract()
        };

    /// <summary>
    /// Converts kernel external service definitions into the read model the workbench queries.
    /// </summary>
    /// <param name="definitions">The kernel definitions.</param>
    /// <returns>The definitions as read models, without their secrets.</returns>
    internal static IEnumerable<ExternalService> ToReadModel(this IEnumerable<ExternalServiceDefinition> definitions) =>
        [.. definitions.Select(ToReadModel)];

    /// <summary>
    /// Converts a kernel external service definition into the read model the workbench queries.
    /// </summary>
    /// <param name="definition">The kernel definition.</param>
    /// <returns>The definition as a read model, without its secrets.</returns>
    internal static ExternalService ToReadModel(this ExternalServiceDefinition definition) =>
        new(
            definition.Id,
            definition.Name,
            (Contracts.ExternalServices.ExternalServiceEndpointType)definition.Endpoint.Type,
            definition.Endpoint.Http?.Url ?? string.Empty,
            AuthorizationTypeOf(definition.Endpoint.Http),
            definition.Endpoint.Http?.Headers.ToDictionary(_ => _.Key, _ => string.Empty) ?? new Dictionary<string, string>(),
            definition.Endpoint.Database?.Host ?? string.Empty,
            definition.Endpoint.Database?.Port ?? 0,
            definition.Endpoint.Database?.Database ?? string.Empty,
            definition.Endpoint.Database?.Username ?? string.Empty,
            definition.Endpoint.Database?.Options.ToDictionary(_ => _.Key, _ => string.Empty) ?? new Dictionary<string, string>(),
            HeaderValuesSetOf(definition.Endpoint.Http?.Headers))
        {
            AllowWrites = definition.Endpoint.Writes?.AllowWrites ?? false,
            Operations = definition.Endpoint.Writes?.ToContract(includeHeaderValues: false).Operations ?? new Dictionary<string, Contracts.ExternalServices.ExternalServiceOperation>()
        };

    /// <summary>
    /// Saves external service definitions while preserving existing database option values that were left blank.
    /// A blank operation header keeps its stored value only when the endpoint type, URI scheme, host and port are unchanged.
    /// Otherwise, a stored value must be supplied again before the definitions can be saved.
    /// </summary>
    /// <param name="storage">The external service definitions storage.</param>
    /// <param name="definitions">The definitions to save.</param>
    /// <param name="member">The command member associated with the operation headers.</param>
    /// <param name="secrets">The <see cref="IExternalServiceSecrets"/> encrypting the credentials before they are stored.</param>
    /// <returns>A validation error if a header value must be supplied again; otherwise null.</returns>
    internal static async Task<ValidationResult?> SavePreservingBlankValues(
        this IExternalServiceDefinitionsStorage storage,
        IEnumerable<ExternalServiceDefinition> definitions,
        string member,
        IExternalServiceSecrets secrets)
    {
        var prepared = new List<ExternalServiceDefinition>();
        var staged = new Dictionary<ExternalServiceId, ExternalServiceDefinition>();
        foreach (var definition in definitions)
        {
            var updated = definition;

            // What is stored is read only when it matters: to fill in blank values, or to keep the stored text of a credential that has not changed.
            var needsPrevious = HasBlankValues(definition.Endpoint) || secrets.HasPlainTextSecrets(definition);
            if (!staged.TryGetValue(definition.Id, out var previous) && needsPrevious && await storage.Has(definition.Id))
            {
                previous = await storage.Get(definition.Id);
            }

            if (previous is not null && HasBlankValues(definition.Endpoint))
            {
                var (endpoint, problem) = PreserveBlankValues(definition.Endpoint, previous.Endpoint);
                if (problem is not null) return ValidationResult.Error(problem, [member]);
                updated = definition with { Endpoint = endpoint };
            }

            updated = secrets.Protect(updated, previous);
            prepared.Add(updated);
            staged[updated.Id] = updated;
        }

        foreach (var definition in prepared)
        {
            await storage.Save(definition);
        }

        return null;
    }

    static bool HasBlankValues(ExternalServiceEndpoint endpoint) =>
        endpoint.Database?.Options.Values.Any(string.IsNullOrEmpty) == true ||
        endpoint.Writes?.Operations.Values.Any(HasBlankHeaders) == true;

    static bool HasBlankHeaders(ExternalServiceOperation operation) => operation.Headers?.Values.Any(string.IsNullOrEmpty) == true;

    static (ExternalServiceEndpoint Endpoint, string? Problem) PreserveBlankValues(ExternalServiceEndpoint endpoint, ExternalServiceEndpoint previous)
    {
        if (endpoint.Database is { } database && previous.Database is { } previousDatabase && database.Options.Values.Any(string.IsNullOrEmpty))
        {
            var options = database.Options.ToDictionary(_ => _.Key, _ => PreservedOptionValue(_, previousDatabase));
            endpoint = endpoint with { Database = database with { Options = options } };
        }

        if (endpoint.Writes is not { } writes || previous.Writes is not { } previousWrites) return (endpoint, null);

        var (operations, problem) = PreserveOperationHeaders(writes, previousWrites, HasSameAddress(endpoint, previous));
        return (endpoint with { Writes = writes with { Operations = operations } }, problem);
    }

    static bool HasSameAddress(ExternalServiceEndpoint endpoint, ExternalServiceEndpoint previous) =>
        endpoint.Type == previous.Type &&
        Uri.TryCreate(endpoint.Http?.Url.Value, UriKind.Absolute, out var address) &&
        Uri.TryCreate(previous.Http?.Url.Value, UriKind.Absolute, out var previousAddress) &&
        address.Host.Length > 0 &&
        address.Scheme == previousAddress.Scheme &&
        StringComparer.OrdinalIgnoreCase.Equals(address.Host, previousAddress.Host) &&
        address.Port == previousAddress.Port;

    static (IReadOnlyDictionary<string, ExternalServiceOperation> Operations, string? Problem) PreserveOperationHeaders(
        ExternalServiceWrites writes,
        ExternalServiceWrites previous,
        bool sameAddress)
    {
        var operations = new Dictionary<string, ExternalServiceOperation>();
        foreach (var (name, operation) in writes.Operations)
        {
            if (!HasBlankHeaders(operation) || !previous.Operations.TryGetValue(name, out var previousOperation))
            {
                operations.Add(name, operation);
                continue;
            }

            var (headers, missingHeader) = PreserveHeaders(operation.OperationHeaders, previousOperation.OperationHeaders, sameAddress);
            if (missingHeader is not null)
            {
                return (writes.Operations, $"The value of header '{missingHeader}' on operation '{name}' must be given again, because the address of the service changed or several stored headers share that name.");
            }

            operations.Add(name, operation with { Headers = headers });
        }

        return (operations, null);
    }

    static (IReadOnlyDictionary<string, string> Headers, string? MissingHeader) PreserveHeaders(
        IReadOnlyDictionary<string, string> headers,
        IReadOnlyDictionary<string, string> previous,
        bool sameAddress)
    {
        var stored = previous.ToLookup(_ => _.Key, _ => _.Value, StringComparer.OrdinalIgnoreCase);
        var updated = new Dictionary<string, string>();
        foreach (var (name, value) in headers)
        {
            // An exact name wins, so headers that differ only in case keep their own values.
            string[] candidates = previous.TryGetValue(name, out var exact) ? [exact] : [.. stored[name]];
            if (!string.IsNullOrEmpty(value) || candidates.All(string.IsNullOrEmpty))
            {
                updated.Add(name, value);
                continue;
            }

            if (!sameAddress || candidates.Length > 1) return (headers, name);
            updated.Add(name, candidates[0]);
        }

        return (updated, null);
    }

    static string PreservedOptionValue(KeyValuePair<string, string> option, DatabaseEndpointConfiguration previous)
    {
        if (!string.IsNullOrEmpty(option.Value)) return option.Value;
        return previous.Options.TryGetValue(option.Key, out var value) ? value : option.Value;
    }

    static Dictionary<string, bool> HeaderValuesSetOf(IReadOnlyDictionary<string, string>? headers) =>
        headers?.ToDictionary(_ => _.Key, _ => !string.IsNullOrEmpty(_.Value)) ?? new Dictionary<string, bool>();

    static AuthorizationType AuthorizationTypeOf(HttpEndpointConfiguration? configuration) =>
        configuration?.Authorization.Match(
            _ => AuthorizationType.Basic,
            _ => AuthorizationType.Bearer,
            _ => AuthorizationType.OAuth,
            _ => AuthorizationType.None,
            _ => AuthorizationType.ManagedIdentity) ?? AuthorizationType.None;

    static ExternalServiceEndpoint ToKernel(this Contracts.ExternalServices.ExternalServiceEndpoint endpoint) =>
        new(
            (ExternalServiceEndpointType)endpoint.Type,
            endpoint.Http?.ToKernel(),
            endpoint.Database?.ToKernel(),
            endpoint.Schema?.ToKernel(),
            endpoint.Writes?.ToKernel());

    static Contracts.ExternalServices.ExternalServiceEndpoint ToContract(this ExternalServiceEndpoint endpoint) =>
        new()
        {
            Type = (Contracts.ExternalServices.ExternalServiceEndpointType)endpoint.Type,
            Http = endpoint.Http?.ToContract(),
            Database = endpoint.Database?.ToContract(),
            Schema = endpoint.Schema?.ToContract(),
            Writes = endpoint.Writes?.ToContract(includeHeaderValues: true)
        };

    static ExternalServiceWrites ToKernel(this Contracts.ExternalServices.ExternalServiceWrites writes) =>
        new(
            writes.AllowWrites,
            (writes.Operations ?? new Dictionary<string, Contracts.ExternalServices.ExternalServiceOperation>())
                .ToDictionary(_ => _.Key, _ => _.Value.ToKernel()));

    static Contracts.ExternalServices.ExternalServiceWrites ToContract(this ExternalServiceWrites writes, bool includeHeaderValues) =>
        new()
        {
            AllowWrites = writes.AllowWrites,
            Operations = writes.Operations.ToDictionary(_ => _.Key, _ => _.Value.ToContract(includeHeaderValues))
        };

    static ExternalServiceOperation ToKernel(this Contracts.ExternalServices.ExternalServiceOperation operation) =>
        new(
            (ExternalServiceOperationRole)(int)operation.Role,
            operation.Method ?? string.Empty,
            operation.Route ?? string.Empty,
            (operation.Headers ?? new Dictionary<string, string>()).ToDictionary(_ => _.Key, _ => _.Value),
            (ExternalServiceOperationBody)(int)operation.Body,
            operation.KeyField ?? string.Empty,
            operation.BodyField ?? string.Empty,
            (operation.BodyMap ?? new Dictionary<string, string>()).ToDictionary(_ => _.Key, _ => _.Value),
            (operation.BodyOmit ?? []).ToArray(),
            (operation.BodyValues ?? new Dictionary<string, string>()).ToDictionary(_ => _.Key, _ => _.Value),
            operation.ResponsePath ?? string.Empty,
            (operation.ResponseMatch ?? new Dictionary<string, string>()).ToDictionary(_ => _.Key, _ => _.Value),
            (ExternalServiceOperationIdempotency)(int)operation.Idempotency,
            (operation.HeaderSecrets ?? new Dictionary<string, string>()).ToDictionary(_ => _.Key, _ => _.Value),
            (operation.BodySecrets ?? new Dictionary<string, string>()).ToDictionary(_ => _.Key, _ => _.Value));

    static Contracts.ExternalServices.ExternalServiceOperation ToContract(this ExternalServiceOperation operation, bool includeHeaderValues) =>
        new()
        {
            Role = (Contracts.ExternalServices.ExternalServiceOperationRole)(int)operation.Role,
            Method = operation.Method,
            Route = operation.Route,
            Headers = operation.OperationHeaders.ToDictionary(_ => _.Key, _ => includeHeaderValues ? _.Value : string.Empty),
            HeaderValuesSet = includeHeaderValues ? new Dictionary<string, bool>() : HeaderValuesSetOf(operation.OperationHeaders),
            Body = (Contracts.ExternalServices.ExternalServiceOperationBody)(int)operation.Body,
            KeyField = operation.KeyField,
            BodyField = operation.BodyField,
            BodyMap = operation.OperationBodyMap.ToDictionary(_ => _.Key, _ => _.Value),
            BodyOmit = operation.OperationBodyOmit.ToList(),
            BodyValues = operation.OperationBodyValues.ToDictionary(_ => _.Key, _ => _.Value),
            ResponsePath = operation.ResponsePath,
            ResponseMatch = operation.OperationResponseMatch.ToDictionary(_ => _.Key, _ => _.Value),
            Idempotency = (Contracts.ExternalServices.ExternalServiceOperationIdempotency)(int)operation.Idempotency,
            HeaderSecrets = operation.OperationHeaderSecrets.ToDictionary(_ => _.Key, _ => _.Value),
            BodySecrets = operation.OperationBodySecrets.ToDictionary(_ => _.Key, _ => _.Value)
        };

    static GrpcSchema ToKernel(this Contracts.ExternalServices.GrpcSchema schema) =>
        new((GrpcSchemaSource)schema.Source, schema.FileDescriptorSet is { Length: > 0 } ? schema.FileDescriptorSet : null);

    static Contracts.ExternalServices.GrpcSchema ToContract(this GrpcSchema schema) =>
        new()
        {
            Source = (Contracts.ExternalServices.GrpcSchemaSource)schema.Source,
            FileDescriptorSet = schema.FileDescriptorSet ?? []
        };

    static HttpEndpointConfiguration ToKernel(this Contracts.ExternalServices.HttpEndpointConfiguration configuration)
    {
        var authorization = ExternalServiceAuthorization.None;

        if (configuration.ManagedIdentity is { } managedIdentity)
        {
            authorization = new Concepts.Security.ManagedIdentityAuthorization(managedIdentity.ClientId ?? string.Empty, managedIdentity.Scope ?? string.Empty);
        }
        else if (configuration.Authorization is { } auth)
        {
            if (auth.Value0 is { } basic)
            {
                authorization = new BasicAuthorization(basic.Username, basic.Password);
            }
            else if (auth.Value1 is { } bearer)
            {
                authorization = new BearerTokenAuthorization(bearer.Token);
            }
            else if (auth.Value2 is { } oauth)
            {
                authorization = new OAuthAuthorization(oauth.Authority, oauth.ClientId, oauth.ClientSecret) { Scope = oauth.Scope };
            }
        }

        return new(configuration.Url, authorization, configuration.Headers.AsReadOnly());
    }

    static Contracts.ExternalServices.HttpEndpointConfiguration ToContract(this HttpEndpointConfiguration configuration)
    {
        var result = new Contracts.ExternalServices.HttpEndpointConfiguration
        {
            Url = configuration.Url,
            Headers = configuration.Headers.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        };

        configuration.Authorization.Switch(
            basic => result.Authorization = new(new Contracts.Security.BasicAuthorization
            {
                Username = basic.Username,
                Password = basic.Password
            }),
            bearer => result.Authorization = new(new Contracts.Security.BearerTokenAuthorization
            {
                Token = bearer.Token
            }),
            oauth => result.Authorization = new(new Contracts.Security.OAuthAuthorization
            {
                Authority = oauth.Authority,
                ClientId = oauth.ClientId,
                ClientSecret = oauth.ClientSecret,
                Scope = oauth.Scope
            }),
            none => { },
            managedIdentity => result.ManagedIdentity = new Contracts.Security.ManagedIdentityAuthorization
            {
                ClientId = managedIdentity.ClientId.Value,
                Scope = managedIdentity.Scope.Value
            });

        return result;
    }

    static DatabaseEndpointConfiguration ToKernel(this Contracts.ExternalServices.DatabaseEndpointConfiguration configuration) =>
        new(
            configuration.Host,
            configuration.Port,
            configuration.Database,
            configuration.Username,
            configuration.Password,
            configuration.Options.AsReadOnly());

    static Contracts.ExternalServices.DatabaseEndpointConfiguration ToContract(this DatabaseEndpointConfiguration configuration) =>
        new()
        {
            Host = configuration.Host,
            Port = configuration.Port,
            Database = configuration.Database,
            Username = configuration.Username,
            Password = configuration.Password,
            Options = configuration.Options.ToDictionary(kvp => kvp.Key, kvp => string.Empty)
        };
}
