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
/// <param name="BodyMap">HTTP only: renames read model properties in the request body; the key is the name the service expects, the value the read model property it comes from. Properties not named here keep their name.</param>
/// <param name="BodyOmit">HTTP only: read model properties that are not sent, such as those the service owns.</param>
/// <param name="BodyValues">HTTP only: properties added to the request body; the key is the name the service expects. A value of <c language="csharp">{env:NAME}</c> was read from the environment of the kernel until it was removed; a definition that still holds one is refused when it is registered.</param>
/// <param name="ResponsePath">HTTP only: the dot separated path in the response to the instance, or to a list that holds it, such as <c language="csharp">items</c>. Empty means the response is the instance.</param>
/// <param name="ResponseMatch">HTTP only: when the response holds a list, the properties that select the instance; the key is the property in the response, the value a placeholder such as <c language="csharp">{member}</c> or text. A list without a match, or an empty list, means the instance is absent.</param>
/// <param name="Idempotency">The <see cref="ExternalServiceOperationIdempotency"/> the author states for a write operation. <see cref="ExternalServiceOperationIdempotency.Unspecified"/> resolves from the verb for HTTP and to not idempotent for gRPC; see <see cref="IsIdempotent"/>.</param>
/// <param name="HeaderSecrets">HTTP only: headers whose value is a stored secret; the key is the header name, the value the name of the secret, which can hold <c language="csharp">{key}</c> or a part of a composite key. Resolved when the request is built.</param>
/// <param name="BodySecrets">HTTP only: properties added to the request body whose value is a stored secret; the key is the name the service expects, the value the name of the secret. Resolved when the request is built.</param>
public partial record ExternalServiceOperation(
    ExternalServiceOperationRole Role,
    string Method,
    string Route = "",
    IReadOnlyDictionary<string, string>? Headers = null,
    ExternalServiceOperationBody Body = ExternalServiceOperationBody.ReadModel,
    string KeyField = "",
    string BodyField = "",
    IReadOnlyDictionary<string, string>? BodyMap = null,
    IReadOnlyCollection<string>? BodyOmit = null,
    IReadOnlyDictionary<string, string>? BodyValues = null,
    string ResponsePath = "",
    IReadOnlyDictionary<string, string>? ResponseMatch = null,
    ExternalServiceOperationIdempotency Idempotency = ExternalServiceOperationIdempotency.Unspecified,
    IReadOnlyDictionary<string, string>? HeaderSecrets = null,
    IReadOnlyDictionary<string, string>? BodySecrets = null)
{
    /// <summary>
    /// The placeholder in a route that is replaced by the key of the instance.
    /// </summary>
    public const string KeyPlaceholder = "{key}";

    /// <summary>
    /// Gets the headers of the operation, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationHeaders => Headers ?? new Dictionary<string, string>();

    /// <summary>
    /// Gets the body renames of the operation, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationBodyMap => BodyMap ?? new Dictionary<string, string>();

    /// <summary>
    /// Gets the omitted body properties of the operation, never null.
    /// </summary>
    public IReadOnlyCollection<string> OperationBodyOmit => BodyOmit ?? [];

    /// <summary>
    /// Gets the added body values of the operation, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationBodyValues => BodyValues ?? new Dictionary<string, string>();

    /// <summary>
    /// Gets the headers of the operation that take their value from a stored secret, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationHeaderSecrets => HeaderSecrets ?? new Dictionary<string, string>();

    /// <summary>
    /// Gets the body values of the operation that take their value from a stored secret, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationBodySecrets => BodySecrets ?? new Dictionary<string, string>();

    /// <summary>
    /// Gets the response match of the operation, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationResponseMatch => ResponseMatch ?? new Dictionary<string, string>();

    [global::System.Text.RegularExpressions.GeneratedRegex(@"\{(?<name>[A-Za-z_][A-Za-z0-9_.\-]*)\}", global::System.Text.RegularExpressions.RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial global::System.Text.RegularExpressions.Regex PlaceholderPattern { get; }

    /// <summary>
    /// Gets the names of the placeholders in a text, such as <c language="csharp">group</c> for <c language="csharp">{group}</c>. <c language="csharp">{env:NAME}</c> is a removed environment value, see <see cref="IsEnvironmentValue"/>.
    /// </summary>
    /// <param name="text">The text, such as a route or a response match value.</param>
    /// <returns>The placeholder names, in order, without duplicates.</returns>
    public static IReadOnlyList<string> PlaceholdersOf(string text) =>
        [.. PlaceholderPattern.Matches(text ?? string.Empty).Select(_ => _.Groups["name"].Value).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Gets whether a request value is a removed <c language="csharp">{env:NAME}</c> environment value.
    /// </summary>
    /// <param name="value">The value of a request body value.</param>
    /// <returns>True when the whole value is an environment placeholder.</returns>
    public static bool IsEnvironmentValue(string value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return trimmed.StartsWith("{env:", StringComparison.Ordinal) && trimmed.EndsWith('}');
    }

    /// <summary>
    /// Gets whether an HTTP verb is idempotent by definition (RFC 9110).
    /// </summary>
    /// <param name="verb">The HTTP verb.</param>
    /// <returns>True for GET, HEAD, OPTIONS, PUT and DELETE; false for every other verb, including POST and PATCH.</returns>
    public static bool IsIdempotentVerb(string verb) =>
        verb?.Trim().ToUpperInvariant() switch
        {
            "GET" or "HEAD" or "OPTIONS" or "PUT" or "DELETE" => true,
            _ => false
        };

    /// <summary>
    /// Gets whether repeating the operation leaves the same result, which is what lets a sink replay through it.
    /// A read is always idempotent. A write is what <see cref="Idempotency"/> states; when it is not stated, an HTTP write follows its verb
    /// (RFC 9110: GET, HEAD, OPTIONS, PUT and DELETE are idempotent, POST and PATCH are not) and a gRPC write is not idempotent.
    /// </summary>
    /// <param name="endpointType">The <see cref="ExternalServiceEndpointType"/> of the service the operation belongs to.</param>
    /// <returns>True when repeating the operation is safe.</returns>
    public bool IsIdempotent(ExternalServiceEndpointType endpointType)
    {
        if (Role == ExternalServiceOperationRole.Read) return true;
        return Idempotency switch
        {
            ExternalServiceOperationIdempotency.Idempotent => true,
            ExternalServiceOperationIdempotency.NotIdempotent => false,
            _ => endpointType == ExternalServiceEndpointType.Http && IsIdempotentVerb(Method)
        };
    }
}
