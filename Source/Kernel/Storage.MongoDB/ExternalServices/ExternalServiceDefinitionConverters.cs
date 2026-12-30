// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Storage.MongoDB.ExternalServices;

/// <summary>
/// Provides extension methods for converting between Kernel and MongoDB external service representations.
/// </summary>
public static class ExternalServiceDefinitionConverters
{
    /// <summary>
    /// Converts a Kernel <see cref="Concepts.ExternalServices.ExternalServiceDefinition"/> to a MongoDB <see cref="ExternalServiceDefinition"/>.
    /// </summary>
    /// <param name="definition">The Kernel external service definition.</param>
    /// <returns>The MongoDB external service definition.</returns>
    public static ExternalServiceDefinition ToMongoDB(this Concepts.ExternalServices.ExternalServiceDefinition definition) =>
        new()
        {
            Id = definition.Id,
            Name = definition.Name,
            Endpoint = definition.Endpoint.ToMongoDB()
        };

    /// <summary>
    /// Converts a MongoDB <see cref="ExternalServiceDefinition"/> to a Kernel <see cref="Concepts.ExternalServices.ExternalServiceDefinition"/>.
    /// </summary>
    /// <param name="definition">The MongoDB external service definition.</param>
    /// <returns>The Kernel external service definition.</returns>
    public static Concepts.ExternalServices.ExternalServiceDefinition ToKernel(this ExternalServiceDefinition definition) =>
        new(
            definition.Id,
            definition.Name,
            definition.Endpoint.ToKernel());

    static ExternalServiceEndpoint ToMongoDB(this Concepts.ExternalServices.ExternalServiceEndpoint endpoint) =>
        new()
        {
            Type = endpoint.Type,
            Http = endpoint.Http?.ToMongoDB(),
            Database = endpoint.Database?.ToMongoDB(),
            Schema = endpoint.Schema?.ToMongoDB(),
            Writes = endpoint.Writes?.ToMongoDB()
        };

    static Concepts.ExternalServices.ExternalServiceEndpoint ToKernel(this ExternalServiceEndpoint endpoint) =>
        new(
            endpoint.Type,
            endpoint.Http?.ToKernel(),
            endpoint.Database?.ToKernel(),
            endpoint.Schema?.ToKernel(),
            endpoint.Writes?.ToKernel());

    static ExternalServiceWrites ToMongoDB(this Concepts.ExternalServices.ExternalServiceWrites writes) =>
        new()
        {
            AllowWrites = writes.AllowWrites,
            Operations = writes.Operations.ToDictionary(_ => _.Key, _ => _.Value.ToMongoDB())
        };

    static Concepts.ExternalServices.ExternalServiceWrites ToKernel(this ExternalServiceWrites writes) =>
        new(writes.AllowWrites, writes.Operations.ToDictionary(_ => _.Key, _ => _.Value.ToKernel()));

    static ExternalServiceOperation ToMongoDB(this Concepts.ExternalServices.ExternalServiceOperation operation) =>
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

    static GrpcSchema ToMongoDB(this Concepts.ExternalServices.GrpcSchema schema) =>
        new()
        {
            Source = schema.Source,
            FileDescriptorSet = schema.FileDescriptorSet
        };

    static Concepts.ExternalServices.GrpcSchema ToKernel(this GrpcSchema schema) =>
        new(schema.Source, schema.FileDescriptorSet);

    static HttpEndpointConfiguration ToMongoDB(this Concepts.ExternalServices.HttpEndpointConfiguration configuration)
    {
        var result = new HttpEndpointConfiguration
        {
            Url = configuration.Url,
            Headers = configuration.Headers.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        };

        configuration.Authorization.Switch(
            basic => result.BasicAuthorization = new Security.BasicAuthorization
            {
                Username = basic.Username,
                Password = basic.Password
            },
            bearer => result.BearerTokenAuthorization = new Security.BearerTokenAuthorization
            {
                Token = bearer.Token
            },
            oauth => result.OAuthAuthorization = new Security.OAuthAuthorization
            {
                Authority = oauth.Authority,
                ClientId = oauth.ClientId,
                ClientSecret = oauth.ClientSecret,
                Scope = oauth.Scope
            },
            none => { },
            managedIdentity => result.ManagedIdentityAuthorization = new Observation.Webhooks.ManagedIdentityAuthorization
            {
                ClientId = managedIdentity.ClientId.Value,
                Scope = managedIdentity.Scope.Value
            });

        return result;
    }

    static Concepts.ExternalServices.HttpEndpointConfiguration ToKernel(this HttpEndpointConfiguration configuration)
    {
        ExternalServiceAuthorization authorization;

        if (configuration.BasicAuthorization is not null)
        {
            authorization = new BasicAuthorization(configuration.BasicAuthorization.Username, configuration.BasicAuthorization.Password);
        }
        else if (configuration.BearerTokenAuthorization is not null)
        {
            authorization = new BearerTokenAuthorization(configuration.BearerTokenAuthorization.Token);
        }
        else if (configuration.OAuthAuthorization is not null)
        {
            authorization = new OAuthAuthorization(
                configuration.OAuthAuthorization.Authority,
                configuration.OAuthAuthorization.ClientId,
                configuration.OAuthAuthorization.ClientSecret) { Scope = configuration.OAuthAuthorization.Scope };
        }
        else if (configuration.ManagedIdentityAuthorization is not null)
        {
            authorization = new Concepts.Security.ManagedIdentityAuthorization(configuration.ManagedIdentityAuthorization.ClientId, configuration.ManagedIdentityAuthorization.Scope);
        }
        else
        {
            authorization = ExternalServiceAuthorization.None;
        }

        return new(configuration.Url, authorization, configuration.Headers.AsReadOnly());
    }

    static DatabaseEndpointConfiguration ToMongoDB(this Concepts.ExternalServices.DatabaseEndpointConfiguration configuration) =>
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
