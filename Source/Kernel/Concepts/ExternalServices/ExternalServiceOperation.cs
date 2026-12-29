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
/// <param name="BodyValues">HTTP only: properties added to the request body; the key is the name the service expects. A value of <c language="csharp">{env:NAME}</c> is read from the environment variable when the request is built, so a secret is never stored in a definition or an event.</param>
/// <param name="ResponsePath">HTTP only: the dot separated path in the response to the instance, or to a list that holds it, such as <c language="csharp">items</c>. Empty means the response is the instance.</param>
/// <param name="ResponseMatch">HTTP only: when the response holds a list, the properties that select the instance; the key is the property in the response, the value a placeholder such as <c language="csharp">{member}</c> or text. A list without a match, or an empty list, means the instance is absent.</param>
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
    IReadOnlyDictionary<string, string>? ResponseMatch = null)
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
    /// Gets the response match of the operation, never null.
    /// </summary>
    public IReadOnlyDictionary<string, string> OperationResponseMatch => ResponseMatch ?? new Dictionary<string, string>();

    [global::System.Text.RegularExpressions.GeneratedRegex(@"\{(?<name>[A-Za-z_][A-Za-z0-9_.\-]*)\}", global::System.Text.RegularExpressions.RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial global::System.Text.RegularExpressions.Regex PlaceholderPattern { get; }

    /// <summary>
    /// Gets the names of the placeholders in a text, such as <c language="csharp">group</c> for <c language="csharp">{group}</c>. <c language="csharp">{env:NAME}</c> is not a placeholder.
    /// </summary>
    /// <param name="text">The text, such as a route or a response match value.</param>
    /// <returns>The placeholder names, in order, without duplicates.</returns>
    public static IReadOnlyList<string> PlaceholdersOf(string text) =>
        [.. PlaceholderPattern.Matches(text ?? string.Empty).Select(_ => _.Groups["name"].Value).Distinct(StringComparer.OrdinalIgnoreCase)];
}
