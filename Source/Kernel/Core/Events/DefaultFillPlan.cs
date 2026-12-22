// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Represents what to fill in an object of one schema: the properties that declare a default and the nested objects and
/// array items that hold some, computed once per schema instance.
/// </summary>
/// <remarks>
/// There is one plan per schema declaration, shared by every property that refers to it, so building costs the number of
/// declarations and not the number of routes through them. Types that refer to each other therefore form a cycle of plans;
/// <see cref="Pass"/> stops at the first repetition on the way down.
/// </remarks>
internal sealed class DefaultFillPlan
{
    /// <summary>
    /// The plan of a schema with nothing to fill.
    /// </summary>
    public static readonly DefaultFillPlan None = new();

    readonly List<Entry> _entries = [];

    /// <summary>
    /// Gets whether there is nothing to fill.
    /// </summary>
    public bool IsEmpty => _entries.Count == 0;

    /// <summary>
    /// Builds the plan for an object schema.
    /// </summary>
    /// <param name="schema">The <see cref="JsonSchema"/> of the object.</param>
    /// <param name="typeFormats">The <see cref="ITypeFormats"/> the content is converted with.</param>
    /// <returns>The <see cref="DefaultFillPlan"/>, or <see cref="None"/> when nothing declares a default.</returns>
    public static DefaultFillPlan For(JsonSchema schema, ITypeFormats typeFormats)
    {
        var plans = BuildPlans(schema, typeFormats, out var root);
        RemoveWhatLeadsToNoDefault(plans);
        return root.IsEmpty ? None : root;
    }

    /// <summary>
    /// Fills an object of content.
    /// </summary>
    /// <param name="content">The content to fill.</param>
    /// <returns>A filled copy, or null when nothing was absent or a limit of <see cref="Pass"/> was reached.</returns>
    public ExpandoObject? Fill(ExpandoObject content)
    {
        var pass = new Pass();
        var filled = Fill(content, pass);
        return pass.LimitExceeded ? null : filled;
    }

    /// <summary>
    /// Fills an object of JSON content in place.
    /// </summary>
    /// <param name="content">The content to fill.</param>
    /// <returns>
    /// True if the content was filled. False if nothing was absent or a limit of <see cref="Pass"/> was reached; the object
    /// can then be partly filled and must be discarded in favor of what is stored.
    /// </returns>
    public bool Fill(JsonObject content)
    {
        var pass = new Pass();
        return Fill(content, pass) && !pass.LimitExceeded;
    }

    static List<DefaultFillPlan> BuildPlans(JsonSchema schema, ITypeFormats typeFormats, out DefaultFillPlan root)
    {
        // Resolving a reference gives a new instance every time, so only the declaration identifies a schema seen before.
        var plans = new Dictionary<(Uri Resource, JsonObject Root, string Origin), DefaultFillPlan>();
        var pending = new Queue<(JsonSchema Schema, DefaultFillPlan Plan)>();
        root = PlanFor(schema);
        while (pending.TryDequeue(out var current))
        {
            foreach (var (name, property) in current.Schema.Properties)
            {
                // A protected value is never filled or looked into: its stored form is not the plaintext the schema describes.
                if (IsProtected(property))
                {
                    continue;
                }

                var hasDefault = property.TryGetDeclaredDefault(out _) && !property.HasSchemaMetadata();
                var (nested, items) = NestedSchemas(property);
                if (hasDefault || nested is not null || items is not null)
                {
                    current.Plan._entries.Add(new(name, property, hasDefault, typeFormats, PlanFor(nested), PlanFor(items)));
                }
            }
        }

        return [.. plans.Values];

        DefaultFillPlan PlanFor(JsonSchema? declaration)
        {
            if (declaration is null)
            {
                return None;
            }

            var identity = declaration.DeclarationIdentity;
            if (!plans.TryGetValue(identity, out var plan))
            {
                plans[identity] = plan = new();
                pending.Enqueue((declaration, plan));
            }

            return plan;
        }
    }

    static void RemoveWhatLeadsToNoDefault(List<DefaultFillPlan> plans)
    {
        var parents = plans
            .SelectMany(plan => plan._entries.SelectMany(entry => new[] { (Child: entry.Nested, Parent: plan), (Child: entry.Items, Parent: plan) }))
            .ToLookup(_ => _.Child, _ => _.Parent);
        var leading = plans.Where(plan => plan._entries.Exists(entry => entry.HasDefault)).ToHashSet();
        var pending = new Queue<DefaultFillPlan>(leading);
        while (pending.TryDequeue(out var plan))
        {
            foreach (var parent in parents[plan].Where(leading.Add))
            {
                pending.Enqueue(parent);
            }
        }

        foreach (var plan in plans)
        {
            plan._entries.RemoveAll(entry => !entry.HasDefault && !leading.Contains(entry.Nested) && !leading.Contains(entry.Items));
        }
    }

    static bool IsProtected(JsonSchemaProperty property) =>
        property.GetComplianceMetadata().Any() || property.GetSecurityMetadata().Any();

    static (JsonSchema? Nested, JsonSchema? Items) NestedSchemas(JsonSchemaProperty property)
    {
        var value = ConverterSchemas.ResolveNullable(property);
        var type = ConverterSchemas.TypeOf(value);
        if (type.HasFlag(JsonObjectType.Array) && (value.Item ?? value.ActualSchema.Item) is { } item)
        {
            var itemValue = ConverterSchemas.ResolveNullable(item);
            var isObject = ConverterSchemas.TypeOf(itemValue).HasFlag(JsonObjectType.Object) && !itemValue.IsDictionary;
            return (null, isObject ? itemValue.ActualTypeSchema : null);
        }

        return type.HasFlag(JsonObjectType.Object) && !value.IsDictionary
            ? (value.ActualTypeSchema, null)
            : (null, null);
    }

    static bool TryFind(IDictionary<string, object?> source, string name, out string key, out object? value)
    {
        if (source.TryGetValue(name, out value))
        {
            key = name;
            return true;
        }

        foreach (var candidate in source)
        {
            if (candidate.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                (key, value) = (candidate.Key, candidate.Value);
                return true;
            }
        }

        key = name;
        return false;
    }

    static bool TryFind(JsonObject source, string name, out JsonNode? value)
    {
        if (source.TryGetPropertyValue(name, out value))
        {
            return true;
        }

        foreach (var candidate in source)
        {
            if (candidate.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = candidate.Value;
                return true;
            }
        }

        return false;
    }

    ExpandoObject? Fill(ExpandoObject content, Pass pass)
    {
        if (!pass.TryEnter(this))
        {
            return null;
        }

        IDictionary<string, object?> source = content;
        Dictionary<string, object?>? changes = null;
        foreach (var entry in _entries)
        {
            if (!TryFind(source, entry.Name, out var key, out var value))
            {
                if (entry.HasDefault && pass.TryBeginDefault(entry.DefaultSize))
                {
                    var defaultValue = entry.CreateValue();
                    (changes ??= [])[entry.Name] = entry.FillNested(defaultValue, pass) ?? defaultValue;
                    pass.EndDefault();
                }

                continue;
            }

            var filled = entry.FillNested(value, pass);
            if (filled is not null)
            {
                (changes ??= [])[key] = filled;
            }
        }

        pass.Leave(this);
        if (changes is null)
        {
            return null;
        }

        var copy = new ExpandoObject();
        IDictionary<string, object?> target = copy;
        foreach (var (key, value) in source)
        {
            target[key] = value;
        }

        foreach (var (key, value) in changes)
        {
            target[key] = value;
        }

        return copy;
    }

    bool Fill(JsonObject content, Pass pass)
    {
        if (!pass.TryEnter(this))
        {
            return false;
        }

        var changed = false;
        foreach (var entry in _entries)
        {
            if (!TryFind(content, entry.Name, out var value))
            {
                if (entry.HasDefault && pass.TryBeginDefault(entry.DefaultSize))
                {
                    var defaultValue = entry.CreateNode();
                    entry.FillNestedJson(defaultValue, pass);
                    content[entry.Name] = defaultValue;
                    pass.EndDefault();
                    changed = true;
                }

                continue;
            }

            changed |= entry.FillNestedJson(value, pass);
        }

        pass.Leave(this);
        return changed;
    }

    /// <summary>
    /// Represents one property of a <see cref="DefaultFillPlan"/>.
    /// </summary>
    /// <param name="Name">The name of the property.</param>
    /// <param name="Property">The <see cref="JsonSchemaProperty"/>.</param>
    /// <param name="HasDefault">Whether an absent value is filled from the declared default.</param>
    /// <param name="TypeFormats">The <see cref="ITypeFormats"/> the default is converted with.</param>
    /// <param name="Nested">The plan for the object the property holds.</param>
    /// <param name="Items">The plan for the objects the property's array holds.</param>
    internal sealed record Entry(string Name, JsonSchemaProperty Property, bool HasDefault, ITypeFormats TypeFormats, DefaultFillPlan Nested, DefaultFillPlan Items)
    {
        /* A scalar default is immutable and shared; a structured one is created per fill so no reader can change another's. */
        readonly bool _isStructured = Property.TryGetDeclaredDefault(out var declared) && declared is JsonObject or JsonArray;
        readonly object? _scalar = HasDefault && !(Property.TryGetDeclaredDefault(out var declared) && declared is JsonObject or JsonArray) ? Property.GetDefaultValue(TypeFormats) : null;

        /// <summary>
        /// Gets how many values the declared default consists of.
        /// </summary>
        public int DefaultSize { get; } = HasDefault && Property.TryGetDeclaredDefault(out var declared) ? SizeOf(declared) : 0;

        /// <summary>
        /// Creates the default value as event content holds it.
        /// </summary>
        /// <returns>The value.</returns>
        public object? CreateValue() => _isStructured ? Property.GetDefaultValue(TypeFormats) : _scalar;

        /// <summary>
        /// Creates the default value as JSON.
        /// </summary>
        /// <returns>The value.</returns>
        public JsonNode? CreateNode() => Property.TryGetDeclaredDefault(out var declared) ? declared?.DeepClone() : null;

        /// <summary>
        /// Fills the object or array items a present value holds.
        /// </summary>
        /// <param name="value">The present value.</param>
        /// <param name="pass">The <see cref="Pass"/> the value is filled in.</param>
        /// <returns>The filled value, or null when nothing was absent.</returns>
        public object? FillNested(object? value, Pass pass)
        {
            if (value is ExpandoObject child)
            {
                return Nested.IsEmpty ? null : Nested.Fill(child, pass);
            }

            if (Items.IsEmpty || value is string || value is not IEnumerable enumerable)
            {
                return null;
            }

            var items = enumerable.Cast<object?>().ToArray();
            var changed = false;
            for (var index = 0; index < items.Length; index++)
            {
                if (items[index] is ExpandoObject item && Items.Fill(item, pass) is { } filled)
                {
                    items[index] = filled;
                    changed = true;
                }
            }

            return changed ? items : null;
        }

        /// <summary>
        /// Fills, in place, the object or array items a present JSON value holds.
        /// </summary>
        /// <param name="value">The present value.</param>
        /// <param name="pass">The <see cref="Pass"/> the value is filled in.</param>
        /// <returns>True if anything was filled.</returns>
        public bool FillNestedJson(JsonNode? value, Pass pass)
        {
            if (value is JsonObject child)
            {
                return !Nested.IsEmpty && Nested.Fill(child, pass);
            }

            if (Items.IsEmpty || value is not JsonArray array)
            {
                return false;
            }

            var changed = false;
            foreach (var item in array.OfType<JsonObject>())
            {
                changed |= Items.Fill(item, pass);
            }

            return changed;
        }

        static int SizeOf(JsonNode? value) => value switch
        {
            JsonObject child => 1 + child.Sum(property => SizeOf(property.Value)),
            JsonArray array => 1 + array.Sum(SizeOf),
            _ => 1
        };
    }

    /// <summary>
    /// Represents the filling of one piece of content: which plans are being filled on the way down to the current object.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A recursive schema is filled down to the first repetition; below that the content is left as stored. The same content
    /// filled again stops at the same place, which keeps filling idempotent.
    /// </para>
    /// <para>
    /// Stored content bounds how many defaults it lacks, but not how large each one is, and a default that holds objects with
    /// defaults of their own can double at every level. What defaults hold is therefore limited for the content as a whole.
    /// When a limit is reached nothing is filled: a partly filled event would look complete to its reader.
    /// </para>
    /// </remarks>
    internal sealed class Pass
    {
        const int MaxValuesInsideDefaults = 100_000;
        const int MaxDepthInsideDefaults = 64;

        readonly HashSet<DefaultFillPlan> _filling = [];
        int _openDefaults;
        long _valuesInsideDefaults;

        /// <summary>
        /// Gets whether filling stopped because a limit was reached.
        /// </summary>
        public bool LimitExceeded { get; private set; }

        /// <summary>
        /// Starts filling an object with a plan.
        /// </summary>
        /// <param name="plan">The <see cref="DefaultFillPlan"/> of the object.</param>
        /// <returns>False if the plan is already being filled further up, or a limit was reached.</returns>
        public bool TryEnter(DefaultFillPlan plan)
        {
            if (LimitExceeded || _filling.Contains(plan))
            {
                return false;
            }

            if (_openDefaults > 0 && _filling.Count >= MaxDepthInsideDefaults)
            {
                LimitExceeded = true;
                return false;
            }

            return _filling.Add(plan);
        }

        /// <summary>
        /// Ends filling an object with a plan.
        /// </summary>
        /// <param name="plan">The <see cref="DefaultFillPlan"/> of the object.</param>
        public void Leave(DefaultFillPlan plan) => _filling.Remove(plan);

        /// <summary>
        /// Starts creating a default, and filling what it holds.
        /// </summary>
        /// <param name="size">How many values the default consists of.</param>
        /// <returns>False if a limit was reached.</returns>
        public bool TryBeginDefault(int size)
        {
            // The first value of a default that stored content lacks is bounded by that content, so a long list of items that
            // each lack a scalar is always filled. Everything beyond it is not.
            _valuesInsideDefaults += _openDefaults > 0 ? size : size - 1;
            LimitExceeded |= _valuesInsideDefaults > MaxValuesInsideDefaults;
            if (LimitExceeded)
            {
                return false;
            }

            _openDefaults++;
            return true;
        }

        /// <summary>
        /// Ends creating a default.
        /// </summary>
        public void EndDefault() => _openDefaults--;
    }
}
