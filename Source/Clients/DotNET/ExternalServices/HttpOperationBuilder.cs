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
    bool _withoutBody;

    /// <inheritdoc/>
    public IHttpOperationBuilder WithHeader(string key, string value)
    {
        _headers[key] = value;
        return this;
    }

    /// <inheritdoc/>
    public IHttpOperationBuilder WithoutBody()
    {
        _withoutBody = true;
        return this;
    }

    /// <summary>
    /// Builds the <see cref="ExternalServiceOperation"/>.
    /// </summary>
    /// <returns>The operation.</returns>
    public ExternalServiceOperation Build() =>
        new()
        {
            Role = role,
            Method = method.Method,
            Route = route,
            Headers = _headers,
            Body = _withoutBody ? ExternalServiceOperationBody.Empty : ExternalServiceOperationBody.ReadModel
        };
}
