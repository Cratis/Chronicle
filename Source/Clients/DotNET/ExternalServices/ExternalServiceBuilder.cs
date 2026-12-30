// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Primitives;
using Cratis.Chronicle.Contracts.Security;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents an implementation of <see cref="IExternalServiceBuilder"/>.
/// </summary>
public partial class ExternalServiceBuilder : IExternalServiceBuilder
{
    readonly Dictionary<string, string> _headers = [];
    readonly Dictionary<string, string> _options = [];
    readonly Dictionary<string, ExternalServiceOperation> _operations = [];
    readonly HashSet<string> _httpOperations = [];
    readonly HashSet<string> _grpcOperations = [];
    bool _allowWrites;
    ExternalServiceEndpointType _type = ExternalServiceEndpointType.Http;
    string _url = string.Empty;
    OneOf<BasicAuthorization, BearerTokenAuthorization, OAuthAuthorization>? _authorization;
    ManagedIdentityAuthorization? _managedIdentity;
    byte[]? _grpcDescriptorSet;
    string _host = string.Empty;
    int _port;
    string _database = string.Empty;
    string _username = string.Empty;
    string _password = string.Empty;

    [GeneratedRegex(@"\{[A-Za-z_][A-Za-z0-9_.\-]*\}", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Placeholder { get; }

    /// <inheritdoc/>
    public IExternalServiceBuilder Http(string url)
    {
        _type = ExternalServiceEndpointType.Http;
        _url = url;

        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder Grpc(string url)
    {
        _type = ExternalServiceEndpointType.Grpc;
        _url = url;

        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithGrpcDescriptorSet(byte[] fileDescriptorSet)
    {
        ArgumentNullException.ThrowIfNull(fileDescriptorSet);
        if (fileDescriptorSet.Length == 0)
        {
            throw new ArgumentException("A descriptor set cannot be empty.", nameof(fileDescriptorSet));
        }

        _grpcDescriptorSet = fileDescriptorSet;
        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithGrpcReflection()
    {
        _grpcDescriptorSet = null;
        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithBasicAuth(string username, string password)
    {
        _managedIdentity = null;
        _authorization = new(new BasicAuthorization { Username = username, Password = password });

        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithBearerToken(string token)
    {
        _managedIdentity = null;
        _authorization = new(new BearerTokenAuthorization { Token = token });

        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithOAuth(string authority, string clientId, string clientSecret)
    {
        _managedIdentity = null;
        _authorization = new(new OAuthAuthorization { Authority = authority, ClientId = clientId, ClientSecret = clientSecret });

        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithOAuth(string authority, string clientId, string clientSecret, string scope)
    {
        _managedIdentity = null;
        _authorization = new(new OAuthAuthorization { Authority = authority, ClientId = clientId, ClientSecret = clientSecret, Scope = scope });
        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithManagedIdentity(string scope, string? clientId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        _authorization = null;
        _managedIdentity = new ManagedIdentityAuthorization { ClientId = clientId ?? string.Empty, Scope = scope };
        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder WithHeader(string key, string value)
    {
        _headers[key] = value;

        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder MsSql(string host, string database, string username, string password, int port = 0) =>
        ConfigureDatabase(ExternalServiceEndpointType.MsSql, host, database, username, password, port);

    /// <inheritdoc/>
    public IExternalServiceBuilder PostgreSql(string host, string database, string username, string password, int port = 0) =>
        ConfigureDatabase(ExternalServiceEndpointType.PostgreSql, host, database, username, password, port);

    /// <inheritdoc/>
    public IExternalServiceBuilder WithOption(string key, string value)
    {
        _options[key] = value;

        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder AllowWrites()
    {
        _allowWrites = true;
        return this;
    }

    /// <inheritdoc/>
    public IExternalServiceBuilder HttpUpsert(string name, HttpMethod method, string route, Action<IHttpOperationBuilder>? configure = null) =>
        AddHttp(name, ExternalServiceOperationRole.Upsert, method, route, configure);

    /// <inheritdoc/>
    public IExternalServiceBuilder HttpRemove(string name, HttpMethod method, string route, Action<IHttpOperationBuilder>? configure = null) =>
        AddHttp(name, ExternalServiceOperationRole.Remove, method, route, configure);

    /// <inheritdoc/>
    public IExternalServiceBuilder HttpRead(string name, HttpMethod method, string route, Action<IHttpOperationBuilder>? configure = null) =>
        AddHttp(name, ExternalServiceOperationRole.Read, method, route, configure);

    /// <inheritdoc/>
    public IExternalServiceBuilder GrpcUpsert(string name, string method, string keyField, string bodyField = "") =>
        AddGrpc(name, ExternalServiceOperationRole.Upsert, method, keyField, bodyField);

    /// <inheritdoc/>
    public IExternalServiceBuilder GrpcUpsert(string name, string method, string keyField, ExternalServiceIdempotency idempotency, string bodyField = "") =>
        AddGrpc(name, ExternalServiceOperationRole.Upsert, method, keyField, bodyField, idempotency);

    /// <inheritdoc/>
    public IExternalServiceBuilder GrpcRemove(string name, string method, string keyField, ExternalServiceIdempotency idempotency) =>
        AddGrpc(name, ExternalServiceOperationRole.Remove, method, keyField, string.Empty, idempotency);

    /// <inheritdoc/>
    public IExternalServiceBuilder GrpcRemove(string name, string method, string keyField) =>
        AddGrpc(name, ExternalServiceOperationRole.Remove, method, keyField, string.Empty);

    /// <inheritdoc/>
    public IExternalServiceBuilder GrpcRead(string name, string method, string keyField) =>
        AddGrpc(name, ExternalServiceOperationRole.Read, method, keyField, string.Empty);

    /// <summary>
    /// Builds the <see cref="ExternalServiceDefinition"/>.
    /// </summary>
    /// <param name="id">The identifier of the external service.</param>
    /// <param name="name">The human-readable name of the external service.</param>
    /// <returns>The built <see cref="ExternalServiceDefinition"/>.</returns>
    /// <exception cref="InvalidOperationException">A gRPC descriptor set was given to an endpoint that is not gRPC.</exception>
    public ExternalServiceDefinition Build(string id, string name)
    {
        var endpoint = new ExternalServiceEndpoint { Type = _type };

        if (_grpcDescriptorSet is not null && _type != ExternalServiceEndpointType.Grpc)
        {
            throw new InvalidOperationException($"The external service '{name}' has a gRPC descriptor set, but it is not a gRPC endpoint.");
        }

        ValidateOperations(name);

        if (_type is ExternalServiceEndpointType.Http or ExternalServiceEndpointType.Grpc)
        {
            endpoint.Http = new HttpEndpointConfiguration
            {
                Url = _url,
                Authorization = _authorization,
                ManagedIdentity = _managedIdentity,
                Headers = _headers
            };
        }
        else
        {
            endpoint.Database = new DatabaseEndpointConfiguration
            {
                Host = _host,
                Port = _port,
                Database = _database,
                Username = _username,
                Password = _password,
                Options = _options
            };
        }

        if (_grpcDescriptorSet is not null)
        {
            endpoint.Schema = new GrpcSchema { Source = GrpcSchemaSource.Descriptor, FileDescriptorSet = _grpcDescriptorSet };
        }

        if (_allowWrites || _operations.Count > 0)
        {
            endpoint.Writes = new ExternalServiceWrites { AllowWrites = _allowWrites, Operations = _operations };
        }

        return new ExternalServiceDefinition
        {
            Id = id,
            Name = name,
            Endpoint = endpoint
        };
    }

    static Contracts.ExternalServices.ExternalServiceOperationIdempotency ToContract(ExternalServiceIdempotency? idempotency) => idempotency switch
    {
        ExternalServiceIdempotency.Idempotent => Contracts.ExternalServices.ExternalServiceOperationIdempotency.Idempotent,
        ExternalServiceIdempotency.NotIdempotent => Contracts.ExternalServices.ExternalServiceOperationIdempotency.NotIdempotent,
        _ => Contracts.ExternalServices.ExternalServiceOperationIdempotency.Unspecified
    };

    static bool IsServiceMethod(string method)
    {
        var slash = method.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 && slash < method.Length - 1 && method.IndexOf('/', slash + 1) < 0;
    }

    ExternalServiceBuilder AddHttp(string name, ExternalServiceOperationRole role, HttpMethod method, string route, Action<IHttpOperationBuilder>? configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentException.ThrowIfNullOrWhiteSpace(route);
        var builder = new HttpOperationBuilder(role, method, route);
        configure?.Invoke(builder);
        _operations[name] = builder.Build();
        _httpOperations.Add(name);
        return this;
    }

    ExternalServiceBuilder AddGrpc(string name, ExternalServiceOperationRole role, string method, string keyField, string bodyField, ExternalServiceIdempotency? idempotency = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyField);
        _operations[name] = new ExternalServiceOperation { Role = role, Method = method, KeyField = keyField, BodyField = bodyField, Idempotency = ToContract(idempotency) };
        _grpcOperations.Add(name);
        return this;
    }

    void ValidateOperations(string serviceName)
    {
        if (_httpOperations.Count > 0 && _type != ExternalServiceEndpointType.Http)
        {
            throw new InvalidOperationException($"The external service '{serviceName}' declares HTTP operations ({string.Join(", ", _httpOperations)}), but it is not an HTTP endpoint.");
        }

        if (_grpcOperations.Count > 0 && _type != ExternalServiceEndpointType.Grpc)
        {
            throw new InvalidOperationException($"The external service '{serviceName}' declares gRPC operations ({string.Join(", ", _grpcOperations)}), but it is not a gRPC endpoint.");
        }

        if (_httpOperations.FirstOrDefault(_ => !Placeholder.IsMatch(_operations[_].Route)) is { } name)
        {
            throw new InvalidOperationException($"The route of operation '{name}' of the external service '{serviceName}' must contain '{{key}}', or a placeholder such as '{{group}}' for a part of the key, where the instance goes.");
        }

        if (_grpcOperations.FirstOrDefault(_ => !IsServiceMethod(_operations[_].Method)) is { } invalid)
        {
            throw new InvalidOperationException($"The method of operation '{invalid}' of the external service '{serviceName}' must be 'package.Service/Method'.");
        }
    }

    ExternalServiceBuilder ConfigureDatabase(ExternalServiceEndpointType type, string host, string database, string username, string password, int port)
    {
        _type = type;
        _host = host;
        _database = database;
        _username = username;
        _password = password;
        _port = port;

        return this;
    }
}
