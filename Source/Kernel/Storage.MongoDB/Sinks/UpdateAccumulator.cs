// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Accumulates the update operations, array filters and null parents a changeset is converted into.
/// </summary>
/// <remarks>
/// The first operation starts the <see cref="UpdateDefinition{TDocument}"/>; every later one is chained onto it, so
/// the order the operations are added in is the order MongoDB sees them.
/// </remarks>
internal sealed partial class UpdateAccumulator
{
    readonly Dictionary<string, List<(BsonDocument Filter, string Alias)>> _aliases = new(StringComparer.Ordinal);
    readonly HashSet<string> _usedAliases = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the update built so far, or null when no operation has been added.
    /// </summary>
    public UpdateDefinition<BsonDocument>? Definition { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether anything has changed.
    /// </summary>
    public bool HasChanges { get; set; }

    /// <summary>
    /// Gets the array filters the operations are positioned with.
    /// </summary>
    public ArrayFilters ArrayFilters { get; } = new();

    /// <summary>
    /// Gets the paths of non-indexed parents that must be unset when null before a leaf is written beneath them.
    /// </summary>
    public HashSet<string> NullParentPaths { get; } = [];

    /// <summary>
    /// Gets the indexed parents that must be unset when null before a leaf is written beneath them.
    /// </summary>
    public List<NullArrayParent> NullArrayParents { get; } = [];

    [GeneratedRegex(@"\$\[(?<identifier>\w+)\]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex PositionalMarker { get; }

    /// <summary>
    /// Add a $set operation.
    /// </summary>
    /// <param name="property">The MongoDB property to set.</param>
    /// <param name="value">The value to set.</param>
    public void Set(string property, BsonValue value) =>
        Definition = Definition is not null ? Definition.Set(property, value) : Builders<BsonDocument>.Update.Set(property, value);

    /// <summary>
    /// Add a $max operation.
    /// </summary>
    /// <param name="property">The MongoDB property to move forward.</param>
    /// <param name="value">The value to take the maximum with.</param>
    public void Max(string property, BsonValue value) =>
        Definition = Definition is not null ? Definition.Max(property, value) : Builders<BsonDocument>.Update.Max(property, value);

    /// <summary>
    /// Add an $unset operation.
    /// </summary>
    /// <param name="property">The MongoDB property to unset.</param>
    public void Unset(string property) =>
        Definition = Definition is not null ? Definition.Unset(property) : Builders<BsonDocument>.Update.Unset(property);

    /// <summary>
    /// Add a plain $push operation.
    /// </summary>
    /// <param name="property">The MongoDB property of the array.</param>
    /// <param name="value">The value to push.</param>
    public void Push(string property, BsonValue value) =>
        Definition = Definition is not null ? Definition.Push(property, value) : Builders<BsonDocument>.Update.Push(property, value);

    /// <summary>
    /// Add a $push operation using $each with an optional $position and $sort.
    /// </summary>
    /// <param name="property">The MongoDB property of the array.</param>
    /// <param name="value">The value to push.</param>
    /// <param name="position">The optional position to push at.</param>
    /// <param name="sort">The optional sort to order the whole array by.</param>
    public void PushEach(string property, BsonValue value, int? position, SortDefinition<BsonValue>? sort) =>
        Definition = Definition is not null
            ? Definition.PushEach<BsonDocument, BsonValue>(property, [value], position: position, sort: sort)
            : Builders<BsonDocument>.Update.PushEach<BsonValue>(property, [value], position: position, sort: sort);

    /// <summary>
    /// Add a $pull operation by value.
    /// </summary>
    /// <param name="property">The MongoDB property of the array.</param>
    /// <param name="value">The value to pull.</param>
    public void Pull(string property, BsonValue value) =>
        Definition = Definition is not null ? Definition.Pull(property, value) : Builders<BsonDocument>.Update.Pull(property, value);

    /// <summary>
    /// Add a $pull operation by filter.
    /// </summary>
    /// <param name="property">The MongoDB property of the array.</param>
    /// <param name="filter">The filter selecting the elements to pull.</param>
    public void PullFilter(string property, FilterDefinition<BsonDocument> filter) =>
        Definition = Definition is not null ? Definition.PullFilter(property, filter) : Builders<BsonDocument>.Update.PullFilter(property, filter);

    /// <summary>
    /// Add the filters of a property, recording the array path the property is positioned in.
    /// </summary>
    /// <remarks>
    /// MongoDB allows one filter per identifier in an update. When an identifier is already taken, by a different
    /// filter of the same array (one write targeting several children) or by an identifier given to another array,
    /// the filter and the property get an identifier of their own. The returned property is the one to write to.
    /// </remarks>
    /// <param name="property">The <see cref="MongoDBProperty"/> to add the filters of.</param>
    /// <returns>The <see cref="MongoDBProperty"/> positioned with the identifiers the update uses.</returns>
    public MongoDBProperty AddArrayFilters(MongoDBProperty property)
    {
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        var filters = new ArrayFilters();
        foreach (var filter in property.ArrayFilters)
        {
            var declared = AliasOf(filter.Document);
            var alias = declared is null ? null : AliasFor(declared, filter.Document);
            if (alias is null || alias == declared)
            {
                filters.Add(filter);
                continue;
            }

            renamed[declared!] = alias;
            filters.Add(new BsonDocumentArrayFilterDefinition<BsonDocument>(RenameAlias(filter.Document, declared!, alias)));
        }

        // Rewrite every marker in one pass, so a marker renamed to another marker's original name is not renamed again.
        var path = renamed.Count == 0
            ? property.Property
            : PositionalMarker.Replace(property.Property, match => renamed.TryGetValue(match.Groups["identifier"].Value, out var alias) ? $"$[{alias}]" : match.Value);
        var positioned = new MongoDBProperty(path, filters);
        ArrayFilters.AddRange(positioned.Property, positioned.ArrayFilters);
        return positioned;
    }

    /// <summary>
    /// Record a missing parent that has to be unset when null before a leaf is written beneath it.
    /// </summary>
    /// <param name="parent">The <see cref="MongoDBProperty"/> of the parent.</param>
    public void AddNullParent(MongoDBProperty parent)
    {
        if (!parent.ArrayFilters.Any())
        {
            NullParentPaths.Add(parent.Property);
            return;
        }

        var filters = parent.ArrayFilters.ToArray();
        filters[^1] = RestrictToNullParent(parent.Property, filters[^1]);
        NullArrayParents.Add(new NullArrayParent(parent.Property, filters));
    }

    /// <summary>
    /// Gets the non-indexed null parent paths, shallowest first.
    /// </summary>
    /// <returns>The ordered paths.</returns>
    public string[] OrderedNullParentPaths() => NullParentPaths.OrderBy(DepthOf).ToArray();

    /// <summary>
    /// Gets the distinct indexed null parents.
    /// </summary>
    /// <returns>The distinct <see cref="NullArrayParent"/> instances.</returns>
    public NullArrayParent[] DistinctNullArrayParents() => NullArrayParents.DistinctBy(_ => (_.Path, string.Join('|', _.ArrayFilters.Select(filter => filter.Document.ToJson())))).ToArray();

    /// <summary>
    /// Gets the parents to repair before the main write, shallowest first.
    /// </summary>
    /// <returns>The <see cref="NullParentRepair"/> instances.</returns>
    public IEnumerable<NullParentRepair> NullParentRepairs() =>
        NullParentPaths.Select(path => new NullParentRepair(path, []))
            .Concat(DistinctNullArrayParents().Select(_ => new NullParentRepair(_.Path, _.ArrayFilters)))
            .OrderBy(_ => DepthOf(_.Path));

    static int DepthOf(string path) => path.Count(ch => ch == '.');

    static string? AliasOf(BsonDocument filter)
    {
        foreach (var element in filter)
        {
            if (!element.Name.StartsWith('$'))
            {
                var dot = element.Name.IndexOf('.');
                return dot < 0 ? element.Name : element.Name[..dot];
            }

            if (element.Value is BsonArray conditions &&
                conditions.OfType<BsonDocument>().Select(AliasOf).FirstOrDefault(alias => alias is not null) is { } alias)
            {
                return alias;
            }
        }

        return null;
    }

    static BsonDocument RenameAlias(BsonDocument filter, string from, string to)
    {
        var renamed = new BsonDocument();
        foreach (var element in filter)
        {
            if (element.Name.StartsWith('$'))
            {
                var value = element.Value is BsonArray conditions
                    ? new BsonArray(conditions.Select(condition => condition is BsonDocument document ? RenameAlias(document, from, to) : condition))
                    : element.Value;
                renamed.Add(element.Name, value);
                continue;
            }

            var isAliased = string.Equals(element.Name, from, StringComparison.Ordinal) || element.Name.StartsWith($"{from}.", StringComparison.Ordinal);
            renamed.Add(isAliased ? $"{to}{element.Name[from.Length..]}" : element.Name, element.Value);
        }

        return renamed;
    }

    static BsonDocumentArrayFilterDefinition<BsonDocument> RestrictToNullParent(string parentProperty, BsonDocumentArrayFilterDefinition<BsonDocument> innermostFilter)
    {
        var innermost = innermostFilter.Document.DeepClone().AsBsonDocument;

        // The identifier is the innermost marker of the path the filter positions, not whatever field the filter starts with.
        var markerStart = parentProperty.LastIndexOf(".$[", StringComparison.Ordinal) + 1;
        var markerEnd = parentProperty.IndexOf(']', markerStart);
        var identifier = parentProperty[(markerStart + 2)..markerEnd];
        var relativePath = parentProperty[(markerEnd + 2)..];
        innermost[$"{identifier}.{relativePath}"] = new BsonDocument("$type", "null");
        return new BsonDocumentArrayFilterDefinition<BsonDocument>(innermost);
    }

    string AliasFor(string declared, BsonDocument filter)
    {
        if (!_aliases.TryGetValue(declared, out var assigned))
        {
            _aliases[declared] = assigned = [];
        }

        var existing = assigned.Find(_ => _.Filter.Equals(filter));
        if (existing.Alias is not null)
        {
            return existing.Alias;
        }

        // Every identifier, declared or generated, is claimed from one set, so no two filters share one.
        var alias = declared;
        for (var match = 1; !_usedAliases.Add(alias); match++)
        {
            alias = $"{declared}Match{match}";
        }

        assigned.Add((filter, alias));
        return alias;
    }
}
