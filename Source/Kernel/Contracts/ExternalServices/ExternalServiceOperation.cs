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

    /// <summary>
    /// Gets or sets, for HTTP, the renames of read model properties in the request body: the name the service expects to the read model property.
    /// </summary>
    [ProtoMember(9)]
    public IDictionary<string, string> BodyMap { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets, for HTTP, the read model properties that are not sent.
    /// </summary>
    [ProtoMember(10)]
    public IList<string> BodyOmit { get; set; } = [];

    /// <summary>
    /// Gets or sets, for HTTP, properties added to the request body. A value of <c language="csharp">{env:NAME}</c> was read from the environment of the kernel and is no longer supported: registering an operation that holds one is refused. Use <see cref="BodySecrets"/> for a secret.
    /// </summary>
    [ProtoMember(11)]
    public IDictionary<string, string> BodyValues { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets, for HTTP, the dot separated path in the response to the instance, or to the list that holds it. Empty means the response is the instance.
    /// </summary>
    [ProtoMember(12)]
    public string ResponsePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets, for HTTP, the properties that select the instance in a list: the property in the response to a placeholder such as <c language="csharp">{member}</c> or text.
    /// </summary>
    [ProtoMember(13)]
    public IDictionary<string, string> ResponseMatch { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets what is stated about repeating a write operation. Unspecified resolves from the verb for HTTP and to not idempotent for gRPC.
    /// </summary>
    [ProtoMember(14)]
    public ExternalServiceOperationIdempotency Idempotency { get; set; }

    /// <summary>
    /// Gets or sets, for HTTP, headers whose value is a stored secret: the header name to the name of the secret. The secret name can hold <c language="csharp">{key}</c>, or a part of a composite key, so one secret per instance can be used.
    /// </summary>
    /// <remarks>
    /// The value is resolved when the request is built, from the narrowest scope the event store and namespace see, and is never stored in an event, a read model or a log.
    /// </remarks>
    [ProtoMember(15)]
    public IDictionary<string, string> HeaderSecrets { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets, for HTTP, properties added to the request body whose value is a stored secret: the property name to the name of the secret. The secret name can hold <c language="csharp">{key}</c>, or a part of a composite key.
    /// </summary>
    [ProtoMember(16)]
    public IDictionary<string, string> BodySecrets { get; set; } = new Dictionary<string, string>();
}
