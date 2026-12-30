// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Shapes the requests an HTTP operation sends and finds the instance in what it gets back.
/// </summary>
public static partial class ExternalServiceRequestShape
{
    const string EnvironmentPrefix = "env:";

    /// <summary>
    /// Gets or sets how an environment variable is read. Replaceable for testing.
    /// </summary>
    internal static Func<string, string?> ReadEnvironment { get; set; } = global::System.Environment.GetEnvironmentVariable;

    [GeneratedRegex(@"\{(?<name>[A-Za-z_][A-Za-z0-9_.\-]*)\}", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PlaceholderPattern { get; }

    /// <summary>
    /// Replaces the placeholders of a route, or of any text the operation builds a request from.
    /// <c language="csharp">{key}</c> is the key of the instance; any other name is a part of a composite key or, when the state is known, a property of it.
    /// </summary>
    /// <param name="template">The text with placeholders.</param>
    /// <param name="key">The <see cref="ExternalServiceKey"/> of the instance.</param>
    /// <param name="state">The state of the instance, when it is known.</param>
    /// <param name="service">The name of the service, for the failure message.</param>
    /// <param name="operation">The name of the operation, for the failure message.</param>
    /// <returns>The text with every value in place, escaped for use in a URL.</returns>
    /// <exception cref="ExternalServiceCallFailed">Thrown when a placeholder has no value.</exception>
    public static string ResolveRoute(string template, ExternalServiceKey key, JsonObject? state, string service, string operation) =>
        Resolve(template, key, state, service, operation, escape: true);

    /// <summary>
    /// Replaces the placeholders of a text that is not a URL, such as a value to match in a response.
    /// </summary>
    /// <param name="template">The text with placeholders.</param>
    /// <param name="key">The <see cref="ExternalServiceKey"/> of the instance.</param>
    /// <param name="state">The state of the instance, when it is known.</param>
    /// <param name="service">The name of the service, for the failure message.</param>
    /// <param name="operation">The name of the operation, for the failure message.</param>
    /// <returns>The text with every value in place.</returns>
    /// <exception cref="ExternalServiceCallFailed">Thrown when a placeholder has no value.</exception>
    public static string ResolveText(string template, ExternalServiceKey key, JsonObject? state, string service, string operation) =>
        Resolve(template, key, state, service, operation, escape: false);

    /// <summary>
    /// Builds the request body of an operation: the read model with the operation's renames, omissions and added values applied,
    /// or the patch that turns the state read back into the desired state.
    /// </summary>
    /// <param name="operation">The <see cref="ExternalServiceOperation"/>.</param>
    /// <param name="state">The desired state.</param>
    /// <param name="current">The state read back from the service; null when it holds no such instance.</param>
    /// <param name="service">The name of the service, for the failure message.</param>
    /// <param name="operationName">The name of the operation, for the failure message.</param>
    /// <returns>The body as JSON; null when the operation sends none.</returns>
    /// <exception cref="ExternalServiceCallFailed">Thrown when a value comes from an environment variable that is not set.</exception>
    public static JsonNode? Body(ExternalServiceOperation operation, JsonObject state, JsonObject? current, string service, string operationName)
    {
        if (operation.Body == ExternalServiceOperationBody.None) return null;

        var values = ResolveValues(operation, service, operationName);
        return operation.Body switch
        {
            ExternalServiceOperationBody.Patch => JsonPatchOf(operation, state, current, values),
            ExternalServiceOperationBody.MergePatch => MergePatchOf(operation, state, current, values),
            _ => Shape(operation, state, values)
        };
    }

    /// <summary>
    /// Finds the instance in a response.
    /// </summary>
    /// <param name="response">The parsed response, if it had a body.</param>
    /// <param name="operation">The <see cref="ExternalServiceOperation"/> that was called.</param>
    /// <param name="key">The <see cref="ExternalServiceKey"/> of the instance.</param>
    /// <param name="service">The name of the service, for the failure message.</param>
    /// <param name="operationName">The name of the operation, for the failure message.</param>
    /// <returns>The instance; null when the response holds none, such as an empty list.</returns>
    /// <exception cref="ExternalServiceCallFailed">Thrown when the response does not have the shape the operation says it has.</exception>
    public static JsonObject? Select(JsonNode? response, ExternalServiceOperation operation, ExternalServiceKey key, string service, string operationName)
    {
        switch (Walk(response, operation.ResponsePath, () => new ExternalServiceCallFailed(service, operationName, $"the response has no '{operation.ResponsePath}'.")))
        {
            case null:
                return null;
            case JsonValue value when value.GetValueKind() == JsonValueKind.Null:
                return null;
            case JsonObject instance:
                return instance;
            case JsonArray list:
                return SelectFrom(list, operation, key, service, operationName);
            default:
                throw new ExternalServiceCallFailed(service, operationName, "the response did not hold a JSON object or a list of them.");
        }
    }

    /// <summary>
    /// Follows a dot-separated path of property names (matched ignoring case) through a parsed response.
    /// </summary>
    /// <param name="response">The parsed response, if it had a body.</param>
    /// <param name="path">The dot-separated path; empty means the response itself.</param>
    /// <param name="unreachable">Creates the failure to throw when the path leads through something that is not an object.</param>
    /// <returns>The node at the path; null when the response or a node on the path is absent or JSON null.</returns>
    public static JsonNode? Walk(JsonNode? response, string path, Func<Exception> unreachable)
    {
        var node = response;
        foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (node is not JsonObject @object)
            {
                // A path that leads nowhere in an empty or null response means there is nothing there; anything else is a shape that was not declared.
                if (node is null || (node is JsonValue value && value.GetValueKind() == JsonValueKind.Null)) return null;
                throw unreachable();
            }

            node = Find(@object, segment);
        }

        return node;
    }

    static JsonObject? SelectFrom(JsonArray list, ExternalServiceOperation operation, ExternalServiceKey key, string service, string operationName)
    {
        var items = list.OfType<JsonObject>().ToArray();
        var match = operation.OperationResponseMatch;
        if (match.Count == 0)
        {
            return items.Length switch
            {
                0 => null,
                1 => items[0],
                _ => throw new ExternalServiceCallFailed(service, operationName, "the response holds several instances and the operation names no response match to pick one.")
            };
        }

        var expected = match.ToDictionary(_ => _.Key, _ => ResolveText(_.Value, key, null, service, operationName));
        return items.FirstOrDefault(item => expected.All(_ => Find(item, _.Key) is { } found && Text(found) == _.Value));
    }

    static string Resolve(string template, ExternalServiceKey key, JsonObject? state, string service, string operation, bool escape) =>
        PlaceholderPattern.Replace(template, match =>
        {
            var name = match.Groups["name"].Value;
            if (name.Equals("key", StringComparison.OrdinalIgnoreCase))
            {
                return key.IsComposite || !escape ? key.Text : Uri.EscapeDataString(key.Text);
            }

            string? value = null;
            if (key.TryGetPart(name, out var part)) value = part;
            else if (state is not null && Find(state, name) is { } property) value = Text(property);

            if (value is null) throw new ExternalServiceCallFailed(service, operation, $"there is no value for '{{{name}}}'; the key and the state have no such property.");
            return escape ? Uri.EscapeDataString(value) : value;
        });

    static Dictionary<string, JsonNode?> ResolveValues(ExternalServiceOperation operation, string service, string operationName)
    {
        var values = new Dictionary<string, JsonNode?>();
        foreach (var (name, value) in operation.OperationBodyValues)
        {
            values[name] = JsonValue.Create(ResolveValue(value, service, operationName));
        }

        return values;
    }

    static string ResolveValue(string value, string service, string operationName)
    {
        var trimmed = value.Trim();
        if (!trimmed.StartsWith("{" + EnvironmentPrefix, StringComparison.Ordinal) || !trimmed.EndsWith('}')) return value;

        var variable = trimmed[(EnvironmentPrefix.Length + 1)..^1];
        return ReadEnvironment(variable)
            ?? throw new ExternalServiceCallFailed(service, operationName, $"the environment variable '{variable}' that supplies a request value is not set.");
    }

    static JsonObject Shape(ExternalServiceOperation operation, JsonObject state, Dictionary<string, JsonNode?> values)
    {
        var body = new JsonObject();
        foreach (var (name, value) in state)
        {
            if (IsOmitted(operation, name)) continue;
            body[TargetName(operation, name)] = value?.DeepClone();
        }

        foreach (var (name, value) in values)
        {
            body[name] = value?.DeepClone();
        }

        return body;
    }

    static JsonArray JsonPatchOf(ExternalServiceOperation operation, JsonObject state, JsonObject? current, Dictionary<string, JsonNode?> values)
    {
        var patch = new JsonArray();
        foreach (var (name, value) in state)
        {
            if (IsOmitted(operation, name) || SameAs(value, current, name)) continue;

            var present = current is not null && Find(current, name) is not null;
            patch.Add(new JsonObject
            {
                ["op"] = present ? "replace" : "add",
                ["path"] = "/" + Pointer(TargetName(operation, name)),
                ["value"] = value?.DeepClone()
            });
        }

        if (patch.Count == 0) return patch;

        // A value from the environment is not read back, so it is written with every patch that is sent.
        foreach (var (name, value) in values)
        {
            patch.Add(new JsonObject { ["op"] = "add", ["path"] = "/" + Pointer(name), ["value"] = value?.DeepClone() });
        }

        return patch;
    }

    static JsonObject MergePatchOf(ExternalServiceOperation operation, JsonObject state, JsonObject? current, Dictionary<string, JsonNode?> values)
    {
        var patch = new JsonObject();
        foreach (var (name, value) in state)
        {
            if (IsOmitted(operation, name) || SameAs(value, current, name)) continue;
            patch[TargetName(operation, name)] = value?.DeepClone();
        }

        if (patch.Count == 0) return patch;
        foreach (var (name, value) in values)
        {
            patch[name] = value?.DeepClone();
        }

        return patch;
    }

    static bool SameAs(JsonNode? desired, JsonObject? current, string name)
    {
        if (current is null) return false;
        var probe = new JsonObject { [name] = desired?.DeepClone() };
        var other = Find(current, name);
        var read = new JsonObject { [name] = other?.DeepClone() };
        return ExternalServiceState.AreEquivalent(probe, read);
    }

    static bool IsOmitted(ExternalServiceOperation operation, string name) =>
        operation.OperationBodyOmit.Any(_ => string.Equals(_, name, StringComparison.OrdinalIgnoreCase));

    static string TargetName(ExternalServiceOperation operation, string name)
    {
        foreach (var (target, source) in operation.OperationBodyMap)
        {
            if (string.Equals(source, name, StringComparison.OrdinalIgnoreCase)) return target;
        }

        return name;
    }

    static string Pointer(string name) => name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    static JsonNode? Find(JsonObject source, string name)
    {
        foreach (var (candidate, value) in source)
        {
            if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)) return value;
        }

        return null;
    }

    static string Text(JsonNode node) => node switch
    {
        JsonValue value when value.TryGetValue<string>(out var text) => text,
        JsonValue value when value.TryGetValue<long>(out var number) => number.ToString(CultureInfo.InvariantCulture),
        _ => node.ToJsonString().Trim('"')
    };
}
