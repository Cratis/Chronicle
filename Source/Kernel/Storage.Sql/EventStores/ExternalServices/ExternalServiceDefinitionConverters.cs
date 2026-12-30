// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices;

/// <summary>
/// Provides extension methods for converting between Kernel and SQL external service representations.
/// </summary>
public static class ExternalServiceDefinitionConverters
{
    /// <summary>
    /// Converts a Kernel <see cref="Concepts.ExternalServices.ExternalServiceDefinition"/> to a SQL <see cref="ExternalServiceDefinition"/>.
    /// </summary>
    /// <param name="definition">The Kernel external service definition.</param>
    /// <returns>The SQL external service definition.</returns>
    public static ExternalServiceDefinition ToSql(this Concepts.ExternalServices.ExternalServiceDefinition definition) =>
        new()
        {
            Id = definition.Id.Value,
            Name = definition.Name,
            Endpoint = definition.Endpoint.ToSql()
        };

    /// <summary>
    /// Converts a SQL <see cref="ExternalServiceDefinition"/> to a Kernel <see cref="Concepts.ExternalServices.ExternalServiceDefinition"/>.
    /// </summary>
    /// <param name="definition">The SQL external service definition.</param>
    /// <returns>The Kernel external service definition.</returns>
    public static Concepts.ExternalServices.ExternalServiceDefinition ToKernel(this ExternalServiceDefinition definition) =>
        new(
            new ExternalServiceId(definition.Id),
            definition.Name,
            definition.Endpoint.ToKernel());

    static ExternalServiceEndpoint ToSql(this Concepts.ExternalServices.ExternalServiceEndpoint endpoint) =>
        new()
        {
            Type = endpoint.Type,
            Http = endpoint.Http?.ToSql(),
            Database = endpoint.Database?.ToSql(),
            Schema = endpoint.Schema?.ToSql(),
            Writes = endpoint.Writes?.ToSql()
        };

    static Concepts.ExternalServices.ExternalServiceEndpoint ToKernel(this ExternalServiceEndpoint endpoint) =>
        new(
            endpoint.Type,
            endpoint.Http?.ToKernel(),
            endpoint.Database?.ToKernel(),
            endpoint.Schema?.ToKernel(),
            endpoint.Writes?.ToKernel());

    static ExternalServiceWrites ToSql(this Concepts.ExternalServices.ExternalServiceWrites writes) =>
        new()
        {
            AllowWrites = writes.AllowWrites,
            Operations = writes.Operations.ToDictionary(_ => _.Key, _ => _.Value.ToSql())
        };

    static Concepts.ExternalServices.ExternalServiceWrites ToKernel(this ExternalServiceWrites writes) =>
        new(writes.AllowWrites, writes.Operations.ToDictionary(_ => _.Key, _ => _.Value.ToKernel()));

    static ExternalServiceOperation ToSql(this Concepts.ExternalServices.ExternalServiceOperation operation) =>
        new()
        {
            Role = operation.Role,
            Method = operation.Method,
            Route = operation.Route,
            Headers = operation.OperationHeaders.ToDictionary(_ => _.Key, _ => _.Value),
            Body = operation.Body,
            KeyField = operation.KeyField,
            BodyField = operation.BodyField,
            BodyMap = operation.OperationBodyMap.ToDictionary(_ => _.Key, _ => _.Value),
            BodyOmit = operation.OperationBodyOmit.ToList(),
            BodyValues = operation.OperationBodyValues.ToDictionary(_ => _.Key, _ => _.Value),
            ResponsePath = operation.ResponsePath,
            ResponseMatch = operation.OperationResponseMatch.ToDictionary(_ => _.Key, _ => _.Value),
            Idempotency = operation.Idempotency,
            HeaderSecrets = operation.OperationHeaderSecrets.ToDictionary(_ => _.Key, _ => _.Value),
            BodySecrets = operation.OperationBodySecrets.ToDictionary(_ => _.Key, _ => _.Value)
        };

    static Concepts.ExternalServices.ExternalServiceOperation ToKernel(this ExternalServiceOperation operation) =>
        new(operation.Role, operation.Method, operation.Route, operation.Headers.ToDictionary(_ => _.Key, _ => _.Value), operation.Body, operation.KeyField, operation.BodyField, operation.BodyMap?.ToDictionary(_ => _.Key, _ => _.Value), operation.BodyOmit?.ToList(), operation.BodyValues?.ToDictionary(_ => _.Key, _ => _.Value), operation.ResponsePath ?? string.Empty, operation.ResponseMatch?.ToDictionary(_ => _.Key, _ => _.Value), operation.Idempotency, operation.HeaderSecrets?.ToDictionary(_ => _.Key, _ => _.Value), operation.BodySecrets?.ToDictionary(_ => _.Key, _ => _.Value));

    static GrpcSchema ToSql(this Concepts.ExternalServices.GrpcSchema schema) =>
        new()
        {
            Source = schema.Source,
            FileDescriptorSet = schema.FileDescriptorSet
        };

    static Concepts.ExternalServices.GrpcSchema ToKernel(this GrpcSchema schema) =>
        new(schema.Source, schema.FileDescriptorSet);

    static HttpEndpointConfiguration ToSql(this Concepts.ExternalServices.HttpEndpointConfiguration configuration)
    {
        var result = new HttpEndpointConfiguration
        {
            Url = configuration.Url,
            Headers = configuration.Headers.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        };

        configuration.Authorization.Switch(
            basic =>
            {
                result.BasicAuthUsername = basic.Username;
                result.BasicAuthPassword = basic.Password;
            },
            bearer => result.BearerToken = bearer.Token,
            oauth =>
            {
                result.OAuthAuthority = oauth.Authority;
                result.OAuthClientId = oauth.ClientId;
                result.OAuthClientSecret = oauth.ClientSecret;
                result.OAuthScope = oauth.Scope;
            },
            none => { },
            managedIdentity =>
            {
                result.ManagedIdentityClientId = managedIdentity.ClientId.Value;
                result.ManagedIdentityScope = managedIdentity.Scope.Value;
            });

        return result;
    }

    static Concepts.ExternalServices.HttpEndpointConfiguration ToKernel(this HttpEndpointConfiguration configuration)
    {
        ExternalServiceAuthorization authorization;

        if (configuration.BasicAuthUsername is not null && configuration.BasicAuthPassword is not null)
        {
            authorization = new BasicAuthorization(configuration.BasicAuthUsername, configuration.BasicAuthPassword);
        }
        else if (configuration.BearerToken is not null)
        {
            authorization = new BearerTokenAuthorization(configuration.BearerToken);
        }
        else if (configuration.OAuthAuthority is not null && configuration.OAuthClientId is not null && configuration.OAuthClientSecret is not null)
        {
            authorization = new OAuthAuthorization(
                configuration.OAuthAuthority,
                configuration.OAuthClientId,
                configuration.OAuthClientSecret) { Scope = configuration.OAuthScope ?? string.Empty };
        }
        else if (configuration.ManagedIdentityScope is not null)
        {
            authorization = new Concepts.Security.ManagedIdentityAuthorization(configuration.ManagedIdentityClientId ?? string.Empty, configuration.ManagedIdentityScope);
        }
        else
        {
            authorization = ExternalServiceAuthorization.None;
        }

        return new(configuration.Url, authorization, configuration.Headers.AsReadOnly());
    }

    static DatabaseEndpointConfiguration ToSql(this Concepts.ExternalServices.DatabaseEndpointConfiguration configuration) =>
        new()
        {
            Host = configuration.Host,
            Port = configuration.Port,
            Database = configuration.Database,
            Username = configuration.Username,
            Password = configuration.Password,
            Options = configuration.Options.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        };

    static Concepts.ExternalServices.DatabaseEndpointConfiguration ToKernel(this DatabaseEndpointConfiguration configuration) =>
        new(
            configuration.Host,
            configuration.Port,
            configuration.Database,
            configuration.Username,
            configuration.Password,
            configuration.Options.AsReadOnly());
}
