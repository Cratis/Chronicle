// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents an implementation of <see cref="IHttpOperationBuilder"/>.
/// </summary>
/// <param name="role">The <see cref="ExternalServiceOperationRole"/> of the operation.</param>
/// <param name="method">The HTTP method.</param>
/// <param name="route">The route relative to the base address of the service, with <c language="text">{key}</c> where the key goes.</param>
public class HttpOperationBuilder(ExternalServiceOperationRole role, HttpMethod method, string route) : IHttpOperationBuilder
{
    readonly Dictionary<string, string> _headers = [];
    readonly Dictionary<string, string> _bodyMap = [];
    readonly List<string> _bodyOmit = [];
    readonly Dictionary<string, string> _bodyValues = [];
    readonly Dictionary<string, string> _responseMatch = [];
    readonly Dictionary<string, string> _headerSecrets = [];
    readonly Dictionary<string, string> _bodySecrets = [];
    bool _withoutBody;
    ExternalServiceOperationBody? _body;
    ExternalServiceOperationIdempotency _idempotency;
    string _responsePath = string.Empty;

    /// <inheritdoc/>
    public IHttpOperationBuilder WithHeader(string key, string value)
    {
        _headers[key] = value;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder Idempotent()
    {
        _idempotency = ExternalServiceOperationIdempotency.Idempotent;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder NotIdempotent()
    {
        _idempotency = ExternalServiceOperationIdempotency.NotIdempotent;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder WithoutBody()
    {
        _withoutBody = true;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder WithPatchBody()
    {
        _body = ExternalServiceOperationBody.Patch;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder WithMergePatchBody()
    {
        _body = ExternalServiceOperationBody.MergePatch;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder RenameProperty(string serviceName, string readModelProperty)
    {
        _bodyMap[serviceName] = readModelProperty;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder OmitProperty(string readModelProperty)
    {
        _bodyOmit.Add(readModelProperty);
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder WithValue(string serviceName, string value)
    {
        _bodyValues[serviceName] = value;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder WithSecretHeader(string key, string secretName)
    {
        _headerSecrets[key] = secretName;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder WithSecretValue(string serviceName, string secretName)
    {
        _bodySecrets[serviceName] = secretName;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder SelectFromResponse(string path)
    {
        _responsePath = path;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder MatchResponse(string responseProperty, string valueOrPlaceholder)
    {
        _responseMatch[responseProperty] = valueOrPlaceholder;
        return this;
    }

    /// <summary>
    /// Builds the operation.
    /// </summary>
    /// <returns>The <see cref="ExternalServiceOperation"/>.</returns>
    public ExternalServiceOperation Build() =>
        new()
        {
            Role = role,
            Method = method.Method,
            Route = route,
            Headers = _headers,
            Body = _withoutBody ? ExternalServiceOperationBody.Empty : _body ?? ExternalServiceOperationBody.ReadModel,
            BodyMap = _bodyMap,
            BodyOmit = _bodyOmit,
            BodyValues = _bodyValues,
            ResponsePath = _responsePath,
            ResponseMatch = _responseMatch,
            Idempotency = _idempotency,
            HeaderSecrets = _headerSecrets,
            BodySecrets = _bodySecrets
        };
}
