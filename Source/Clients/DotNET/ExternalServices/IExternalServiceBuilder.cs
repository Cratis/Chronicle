// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Defines a fluent builder for configuring an external service.
/// </summary>
public interface IExternalServiceBuilder
{
    /// <summary>
    /// Configures the service as an HTTP endpoint.
    /// </summary>
    /// <param name="url">The base URL of the endpoint.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder Http(string url);

    /// <summary>
    /// Configures the service as a gRPC endpoint a capture can call a method on. The server must have gRPC server reflection
    /// enabled, as the capture reads the method's types from it. Authorization and headers apply as for an HTTP endpoint,
    /// the headers being sent as call metadata.
    /// </summary>
    /// <param name="url">The base URL of the gRPC server, e.g. 'https://spectrum.example.com'.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder Grpc(string url);

    /// <summary>
    /// Describes the messages of a gRPC endpoint with a protobuf descriptor set, so the kernel never asks the server for them.
    /// The server then needs no gRPC reflection. Without this, or with <see cref="WithGrpcReflection"/>, the kernel asks the server by reflection.
    /// </summary>
    /// <param name="fileDescriptorSet">A serialized 'google.protobuf.FileDescriptorSet' of the service and every file it imports, as
    /// 'protoc --descriptor_set_out --include_imports' writes it. The kernel uses what is registered now, so register it again when the service changes.</param>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support descriptor sets.</exception>
    IExternalServiceBuilder WithGrpcDescriptorSet(byte[] fileDescriptorSet) =>
        throw new NotSupportedException("This builder does not support gRPC descriptor sets.");

    /// <summary>
    /// Describes the messages of a gRPC endpoint with a protobuf descriptor set read from a file.
    /// </summary>
    /// <param name="path">The path of the file 'protoc --descriptor_set_out --include_imports' wrote.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder WithGrpcDescriptorSetFile(string path) => WithGrpcDescriptorSet(File.ReadAllBytes(path));

    /// <summary>
    /// Has the kernel ask the gRPC server for its messages through server reflection. That is the default; this undoes a descriptor set.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support choosing how a gRPC endpoint is described.</exception>
    IExternalServiceBuilder WithGrpcReflection() =>
        throw new NotSupportedException("This builder does not support choosing how a gRPC endpoint is described.");

    /// <summary>
    /// Configures basic authentication for an HTTP endpoint.
    /// </summary>
    /// <param name="username">The username.</param>
    /// <param name="password">The password.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder WithBasicAuth(string username, string password);

    /// <summary>
    /// Configures bearer token authentication for an HTTP endpoint.
    /// </summary>
    /// <param name="token">The bearer token.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder WithBearerToken(string token);

    /// <summary>
    /// Configures OAuth authentication for an HTTP endpoint.
    /// </summary>
    /// <param name="authority">The OAuth authority.</param>
    /// <param name="clientId">The OAuth client ID.</param>
    /// <param name="clientSecret">The OAuth client secret.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder WithOAuth(string authority, string clientId, string clientSecret);

    /// <summary>
    /// Configures OAuth client credentials with an optional scope.
    /// </summary>
    /// <param name="authority">The authority.</param>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="clientSecret">The client secret.</param>
    /// <param name="scope">The requested scope.</param>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support scoped OAuth configuration.</exception>
    IExternalServiceBuilder WithOAuth(string authority, string clientId, string clientSecret, string scope) =>
        string.IsNullOrEmpty(scope) ? WithOAuth(authority, clientId, clientSecret) : throw new NotSupportedException("This builder does not support OAuth scope.");

    /// <summary>
    /// Authorizes with a managed or workload identity, so no secret is stored for the service. The kernel acquires the token,
    /// and only for an identity, scope and host the operator approved in the kernel's <c language="text">ExternalServices:ManagedIdentity</c> configuration.
    /// </summary>
    /// <param name="scope">The scope to request a token for, such as 'api://my-service/.default'.</param>
    /// <param name="clientId">The optional client identifier, or null for the system-assigned identity.</param>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support managed identity.</exception>
    IExternalServiceBuilder WithManagedIdentity(string scope, string? clientId = null) =>
        throw new NotSupportedException("This builder does not support managed identity.");

    /// <summary>
    /// Adds a header to send with every HTTP request.
    /// </summary>
    /// <param name="key">The header key.</param>
    /// <param name="value">The header value.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder WithHeader(string key, string value);

    /// <summary>
    /// Configures the service as a Microsoft SQL Server database endpoint.
    /// </summary>
    /// <param name="host">The database host.</param>
    /// <param name="database">The database name.</param>
    /// <param name="username">The username used to connect.</param>
    /// <param name="password">The password used to connect.</param>
    /// <param name="port">The database port. Leave as 0 to use the provider default.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder MsSql(string host, string database, string username, string password, int port = 0);

    /// <summary>
    /// Configures the service as a PostgreSQL database endpoint.
    /// </summary>
    /// <param name="host">The database host.</param>
    /// <param name="database">The database name.</param>
    /// <param name="username">The username used to connect.</param>
    /// <param name="password">The password used to connect.</param>
    /// <param name="port">The database port. Leave as 0 to use the provider default.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder PostgreSql(string host, string database, string username, string password, int port = 0);

    /// <summary>
    /// Adds a provider-specific option to a database endpoint's connection string.
    /// </summary>
    /// <param name="key">The option key.</param>
    /// <param name="value">The option value.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder WithOption(string key, string value);

    /// <summary>
    /// Allows read models and reducers to write state to the service. Without this, the service is read only and a sink that names it is refused.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder AllowWrites();

    /// <summary>
    /// Declares the operation of an HTTP service that creates or replaces one instance. The read model is sent as the JSON body.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The HTTP method, typically PUT or POST.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpUpsert(string name, HttpMethod method, string route, Action<IHttpOperationBuilder>? configure = null);

    /// <summary>
    /// Declares the operation of an HTTP service that removes one instance. Without it, removals are refused.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The HTTP method, typically DELETE.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpRemove(string name, HttpMethod method, string route, Action<IHttpOperationBuilder>? configure = null);

    /// <summary>
    /// Declares the operation of an HTTP service that reads one instance back. A sink needs one, as the previous state is read back from the service.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The HTTP method, typically GET.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpRead(string name, HttpMethod method, string route, Action<IHttpOperationBuilder>? configure = null);

    /// <summary>
    /// Declares an operation of an HTTP service that creates or replaces one instance with a PUT, which is idempotent unless <see cref="IHttpOperationBuilder.NotIdempotent"/> says otherwise.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation, such as <see cref="IHttpOperationBuilder.NotIdempotent"/>.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpPutUpsert(string name, string route, Action<IHttpOperationBuilder>? configure = null) =>
        HttpUpsert(name, HttpMethod.Put, route, configure);

    /// <summary>
    /// Declares an operation of an HTTP service that creates or replaces one instance with a POST, which is not idempotent unless <see cref="IHttpOperationBuilder.Idempotent"/> says the service honors the idempotency key.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation, such as <see cref="IHttpOperationBuilder.Idempotent"/>.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpPostUpsert(string name, string route, Action<IHttpOperationBuilder>? configure = null) =>
        HttpUpsert(name, HttpMethod.Post, route, configure);

    /// <summary>
    /// Declares an operation of an HTTP service that creates or changes one instance with a PATCH, which is not idempotent unless <see cref="IHttpOperationBuilder.Idempotent"/> says so.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation, such as <see cref="IHttpOperationBuilder.Idempotent"/>.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpPatchUpsert(string name, string route, Action<IHttpOperationBuilder>? configure = null) =>
        HttpUpsert(name, HttpMethod.Patch, route, configure);

    /// <summary>
    /// Declares an operation of an HTTP service that removes one instance with a DELETE, which is idempotent unless <see cref="IHttpOperationBuilder.NotIdempotent"/> says otherwise.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpDeleteRemove(string name, string route, Action<IHttpOperationBuilder>? configure = null) =>
        HttpRemove(name, HttpMethod.Delete, route, configure);

    /// <summary>
    /// Declares an operation of an HTTP service that removes one instance with a POST, which is not idempotent unless <see cref="IHttpOperationBuilder.Idempotent"/> says so.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpPostRemove(string name, string route, Action<IHttpOperationBuilder>? configure = null) =>
        HttpRemove(name, HttpMethod.Post, route, configure);

    /// <summary>
    /// Declares an operation of an HTTP service that reads one instance back with a GET. A read is always safe to repeat.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpGetRead(string name, string route, Action<IHttpOperationBuilder>? configure = null) =>
        HttpRead(name, HttpMethod.Get, route, configure);

    /// <summary>
    /// Declares an operation of an HTTP service that reads one instance back with a POST. A read is always safe to repeat.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="route">The route relative to the base URL, with <c language="text">{key}</c> where the key of the instance goes.</param>
    /// <param name="configure">Optional details of the operation.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder HttpPostRead(string name, string route, Action<IHttpOperationBuilder>? configure = null) =>
        HttpRead(name, HttpMethod.Post, route, configure);

    /// <summary>
    /// Declares the unary method of a gRPC service that creates or replaces one instance, stating whether repeating it is safe.
    /// There is no default for a gRPC write: a method has no verb to say it.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The unary method as <c language="text">package.Service/Method</c>.</param>
    /// <param name="keyField">The request message field the key of the instance goes in.</param>
    /// <param name="idempotency">Whether repeating the call leaves the same result; a replay can only go through idempotent writes.</param>
    /// <param name="bodyField">The request message field the read model goes in. Empty means the read model is the request message.</param>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support stating idempotency.</exception>
    IExternalServiceBuilder GrpcUpsert(string name, string method, string keyField, ExternalServiceIdempotency idempotency, string bodyField = "") =>
        throw new NotSupportedException("This builder does not support stating the idempotency of a gRPC operation.");

    /// <summary>
    /// Declares the unary method of a gRPC service that removes one instance, stating whether repeating it is safe.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The unary method as <c language="text">package.Service/Method</c>.</param>
    /// <param name="keyField">The request message field the key of the instance goes in.</param>
    /// <param name="idempotency">Whether repeating the call leaves the same result; a replay can only go through idempotent writes.</param>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support stating idempotency.</exception>
    IExternalServiceBuilder GrpcRemove(string name, string method, string keyField, ExternalServiceIdempotency idempotency) =>
        throw new NotSupportedException("This builder does not support stating the idempotency of a gRPC operation.");

    /// <summary>
    /// Declares the unary method of a gRPC service that creates or replaces one instance, without stating whether repeating it is safe.
    /// A gRPC write that is not stated is treated as not idempotent, so state it with the overload that takes an <see cref="ExternalServiceIdempotency"/>.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The unary method as <c language="text">package.Service/Method</c>.</param>
    /// <param name="keyField">The request message field the key of the instance goes in.</param>
    /// <param name="bodyField">The request message field the read model goes in. Empty means the read model is the request message.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder GrpcUpsert(string name, string method, string keyField, string bodyField = "");

    /// <summary>
    /// Declares the unary method of a gRPC service that removes one instance. Without it, removals are refused.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The unary method as <c language="text">package.Service/Method</c>.</param>
    /// <param name="keyField">The request message field the key of the instance goes in.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder GrpcRemove(string name, string method, string keyField);

    /// <summary>
    /// Declares the unary method of a gRPC service that reads one instance back. A sink needs one, as the previous state is read back from the service.
    /// </summary>
    /// <param name="name">The name sinks refer to the operation by.</param>
    /// <param name="method">The unary method as <c language="text">package.Service/Method</c>.</param>
    /// <param name="keyField">The request message field the key of the instance goes in.</param>
    /// <returns>The builder continuation.</returns>
    IExternalServiceBuilder GrpcRead(string name, string method, string keyField);
}
