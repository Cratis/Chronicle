// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// Represents a named operation on an external service that a sink can use to store, remove or read back state.
/// </summary>
/// <param name="Role">The <see cref="ExternalServiceOperationRole"/> of the operation.</param>
/// <param name="Method">The HTTP verb for an HTTP service; the unary method as <c language="csharp">package.Service/Method</c> for a gRPC service.</param>
/// <param name="Route">HTTP only: the route relative to the base address, with <c language="csharp">{key}</c> where the key of the instance goes.</param>
/// <param name="Headers">HTTP only: headers sent with every call of the operation, in addition to the headers of the service.</param>
/// <param name="Body">HTTP only: what the request carries as its body.</param>
/// <param name="KeyField">gRPC only: the request message field the key of the instance is put in.</param>
/// <param name="BodyField">gRPC only: the request message field the read model is put in; empty means the read model is the request message.</param>
public record ExternalServiceOperation(
    ExternalServiceOperationRole Role,
    string Method,
    string Route = "",
    IReadOnlyDictionary<string, string>? Headers = null,
    ExternalServiceOperationBody Body = ExternalServiceOperationBody.ReadModel,
    string KeyField = "",
    string BodyField = "")
{
    /// <summary>
    /// The placeholder in a route that is replaced by the key of the instance.
    /// </summary>
    public const string KeyPlaceholder = "{key}";

    /// <summary>
    /// Gets the headers of the operation, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationHeaders => Headers ?? new Dictionary<string, string>();
}
