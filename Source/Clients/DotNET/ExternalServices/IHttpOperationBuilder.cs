// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Defines a builder for the details of an HTTP operation of an external service.
/// </summary>
public interface IHttpOperationBuilder
{
    /// <summary>
    /// Adds a header sent with every call of the operation, in addition to the headers of the service.
    /// </summary>
    /// <param name="key">The header key.</param>
    /// <param name="value">The header value.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithHeader(string key, string value);

    /// <summary>
    /// Sends no request body. Without this the read model is sent as JSON in the shape the service expects.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithoutBody();
}
