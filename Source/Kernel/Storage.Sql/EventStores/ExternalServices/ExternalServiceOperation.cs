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

    /// <summary>
    /// Gets or sets the renames of read model properties in the request body.
    /// </summary>
    public IDictionary<string, string> BodyMap { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets the read model properties that are not sent.
    /// </summary>
    public IList<string> BodyOmit { get; set; } = [];

    /// <summary>
    /// Gets or sets the properties added to the request body.
    /// </summary>
    public IDictionary<string, string> BodyValues { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets the path in the response to the instance.
    /// </summary>
    public string ResponsePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the properties that select the instance in a list.
    /// </summary>
    public IDictionary<string, string> ResponseMatch { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets what is stated about repeating the operation. Stored definitions without it read as unspecified.
    /// </summary>
    public ExternalServiceOperationIdempotency Idempotency { get; set; }

    /// <summary>
    /// Gets or sets the headers whose value is a stored secret: the header name to the name of the secret.
    /// </summary>
    public IDictionary<string, string> HeaderSecrets { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets the body properties whose value is a stored secret: the property name to the name of the secret.
    /// </summary>
    public IDictionary<string, string> BodySecrets { get; set; } = new Dictionary<string, string>();
}
