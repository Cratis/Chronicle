// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas;

public partial class JsonSchema
{
    /// <summary>
    /// Gets whether this node has a context-dependent reference, including an invalid reference value.
    /// </summary>
    internal bool HasContextualReference => Node.ContainsKey("$dynamicRef") || Node.ContainsKey("$recursiveRef");

    /// <summary>
    /// Gets the original declaration location and effective resource base, stable across reference resolution.
    /// </summary>
    internal (Uri Resource, JsonObject Root, string Origin) DeclarationIdentity
    {
        get
        {
            var scope = ResolutionScope;
            return (scope.ResourceBase, scope.OriginRoot, scope.Origin);
        }
    }

    bool HasReferenceKeyword => Node["$ref"] is not null;

    string? ReferenceValue => Node["$ref"]?.GetValue<string>();

    ResolutionContext ResolutionScope => _resolutionContext ?? new(ResourceBase, OriginOf(Node), [ResourceBase], Node);

    /// <summary>
    /// Gets the location of a node in its tree, with every property name escaped as in a JSON pointer.
    /// </summary>
    /// <param name="node">The node to locate.</param>
    /// <returns>The location, unique within the tree.</returns>
    /// <remarks>
    /// <see cref="JsonNode.GetPath"/> does not escape quotes in names on .NET 10, so two declarations can get the same path.
    /// </remarks>
    static string OriginOf(JsonNode node)
    {
        var segments = new Stack<string>();
        for (var current = node; current.Parent is { } parent; current = parent)
        {
            segments.Push(parent is JsonArray
                ? current.GetElementIndex().ToString(CultureInfo.InvariantCulture)
                : current.GetPropertyName().Replace("~", "~0").Replace("/", "~1"));
        }

        return segments.Count == 0 ? "$" : $"$/{string.Join('/', segments)}";
    }

    static ResolutionContext? ScopeFromParent(JsonSchema? root, JsonObject node) => root?.ChildResolutionContext(node);

    /// <summary>
    /// Materializes a JSON tree before sharing it with concurrent readers.
    /// </summary>
    /// <param name="node">The root of the tree to materialize.</param>
    /// <remarks>
    /// On runtimes that can publish competing child collections on first access, <see cref="JsonNode.GetPath"/>
    /// fails for a discarded child even though its parent still points at the container. Property resolution,
    /// reference indexing, metadata walks and direct reads can all trigger first access. Child wrappers reuse
    /// materialized nodes or deep-clone them, preserving materialized containers.
    /// </remarks>
    static void MaterializeNode(JsonNode? node)
    {
        if (node is not (JsonObject or JsonArray)) return;

        var pending = new Stack<JsonNode>();
        pending.Push(node);
        while (pending.TryPop(out var current))
        {
            foreach (var child in ChildrenToMaterialize(current))
            {
                if (child is JsonObject or JsonArray) pending.Push(child);
            }
        }
    }

    static IEnumerable<JsonNode?> ChildrenToMaterialize(JsonNode node) => node switch
    {
        JsonObject obj => ((IDictionary<string, JsonNode?>)obj).Values,
        JsonArray array => array,
        _ => []
    };

    static bool IsChildOf(JsonObject node, JsonObject parent)
    {
        for (var ancestor = node.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ReferenceEquals(ancestor, parent)) return true;
        }
        return false;
    }

    static string? StringValue(JsonObject node, string key) =>
        node[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    static bool IsRecursiveRoot(JsonObject node) =>
        node["$recursiveAnchor"] is JsonValue value && value.TryGetValue<bool>(out var recursive) && recursive;

    static void IndexDynamicAnchor(JsonObject node, Uri resource, ResourceIndexContext index)
    {
        if (!node.ContainsKey("$dynamicAnchor")) return;
        var anchor = StringValue(node, "$dynamicAnchor");
        if (anchor is null || !IsAnchorName(anchor))
        {
            index.IndeterminateResources.Add(resource.AbsoluteUri);
            return;
        }
        if (!index.DynamicGroups.TryGetValue(anchor, out var group)) index.DynamicGroups[anchor] = group = [];
        group.Add(node);
        var key = (resource.AbsoluteUri, anchor);
        if (!index.DynamicAnchors.TryAdd(key, node)) index.IndeterminateResources.Add(resource.AbsoluteUri);
        if (index.Anchors.TryGetValue(key, out var existing) && !ReferenceEquals(existing, node)) index.IndeterminateResources.Add(resource.AbsoluteUri);
        index.Anchors.TryAdd(key, node);
    }

    static bool IsAnchorName(string anchor) =>
        anchor.Length > 0 && IsAnchorStart(anchor[0]) && anchor.All(IsAnchorCharacter);

    static bool IsAnchorStart(char character) => char.IsAsciiLetter(character) || character == '_';

    static bool IsAnchorCharacter(char character) =>
        IsAnchorStart(character) || char.IsAsciiDigit(character) || character is '-' or '.';

    ResolutionContext ChildResolutionContext(JsonObject node)
    {
        var isChild = IsChildOf(node, Node);
        var origin = isChild ? ResolutionScope.Origin + OriginOf(node)[OriginOf(Node).Length..] : OriginOf(node);
        var originRoot = isChild ? ResolutionScope.OriginRoot : node;
        return EnterResource(ResourceId(node, ResourceBase), origin, originRoot);
    }

    ResolutionContext EnterResource(Uri resource, string origin, JsonObject? originRoot = null)
    {
        // Operational resolution retains its entered resources; security classification ignores routes.
        var entered = ResolutionScope.EnteredResources;
        return new(resource, origin, entered.Contains(resource) ? entered : [.. entered, resource], originRoot ?? ResolutionScope.OriginRoot);
    }

    /// <summary>
    /// Identifies the original schema location and the resources entered on the route to a wrapper.
    /// </summary>
    /// <param name="ResourceBase">The effective base URI.</param>
    /// <param name="Origin">The original document location, unchanged by deep cloning.</param>
    /// <param name="EnteredResources">The ordered, distinct entered resources.</param>
    /// <param name="OriginRoot">The original JSON root whose reference identity distinguishes separate schema trees.</param>
    internal sealed record ResolutionContext(Uri ResourceBase, string Origin, IReadOnlyList<Uri> EnteredResources, JsonObject OriginRoot);
}
