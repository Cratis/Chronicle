// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices;

/// <summary>
/// Represents a named operation of an external service in Sql storage.
/// </summary>
public class ExternalServiceOperation
{
    /// <summary>
    /// Gets or sets the <see cref="ExternalServiceOperationRole"/>.
    /// </summary>
    public ExternalServiceOperationRole Role { get; set; }

    /// <summary>
    /// Gets or sets the HTTP verb or the gRPC method.
    /// </summary>
    public string Method { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the HTTP route.
    /// </summary>
    public string Route { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the HTTP headers.
    /// </summary>
    public IDictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets the <see cref="ExternalServiceOperationBody"/>.
    /// </summary>
    public ExternalServiceOperationBody Body { get; set; }

    /// <summary>
    /// Gets or sets the gRPC key field.
    /// </summary>
    public string KeyField { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the gRPC body field.
    /// </summary>
    public string BodyField { get; set; } = string.Empty;
}
