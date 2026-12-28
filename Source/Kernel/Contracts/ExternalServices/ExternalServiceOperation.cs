// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ExternalServices;

/// <summary>
/// Represents a named operation on an external service that a sink can use to store, remove or read back state.
/// </summary>
[ProtoContract]
public class ExternalServiceOperation
{
    /// <summary>
    /// Gets or sets the <see cref="ExternalServiceOperationRole"/> of the operation.
    /// </summary>
    [ProtoMember(1)]
    public ExternalServiceOperationRole Role { get; set; }

    /// <summary>
    /// Gets or sets the HTTP verb for an HTTP service, or the unary method as <c language="csharp">package.Service/Method</c> for a gRPC service.
    /// </summary>
    [ProtoMember(2)]
    public string Method { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets, for HTTP, the route relative to the base address, with <c language="csharp">{key}</c> where the key of the instance goes.
    /// </summary>
    [ProtoMember(3)]
    public string Route { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets, for HTTP, the headers sent with every call of the operation.
    /// </summary>
    [ProtoMember(4, IsRequired = true)]
    public IDictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets, for HTTP, what the request carries as its body.
    /// </summary>
    [ProtoMember(5)]
    public ExternalServiceOperationBody Body { get; set; }

    /// <summary>
    /// Gets or sets, for gRPC, the request message field the key of the instance is put in.
    /// </summary>
    [ProtoMember(6)]
    public string KeyField { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets, for gRPC, the request message field the read model is put in. Empty means the read model is the request message.
    /// </summary>
    [ProtoMember(7)]
    public string BodyField { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets whether each header has a non-empty value. This is populated only when reading services and ignored when registering them.
    /// </summary>
    [ProtoMember(8)]
    public IDictionary<string, bool> HeaderValuesSet { get; set; } = new Dictionary<string, bool>();
}
