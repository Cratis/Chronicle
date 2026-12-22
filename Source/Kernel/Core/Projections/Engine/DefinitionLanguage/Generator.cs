// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Projections.Engine.Expressions.ReadModelProperties;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage;

/// <summary>
/// Generates a projection declaration language string from a <see cref="ProjectionDefinition"/> using the new indentation-based syntax.
/// </summary>
public partial class Generator : IGenerator
{
    const string Tab = "    ";

    /// <inheritdoc/>
    public string Generate(ProjectionDefinition definition, ReadModelDefinition readModelDefinition)
    {
        // The declaration language has no directive for this setting. A declaration without it would re-parse into a
        // different projection, so refuse rather than drop it.
        if (definition.FromEvery.UnmatchedJoinFallback)
        {
            throw new UnexpressibleProjectionDefinition(definition.Identifier, nameof(FromEveryDefinition.UnmatchedJoinFallback));
        }

        if (definition.Graph is not null)
        {
            return GenerateGraph(definition, readModelDefinition);
        }

        var sb = new StringBuilder();
        var readModelName = readModelDefinition.Identifier.Value;
        var projectionName = definition.Identifier.Value;

        // Projection declaration - use the original projection name from the definition
        sb.AppendLine($"projection {projectionName} => {readModelName}");

        // Sequence directive - only output if it's not the default (Log)
        if (definition.EventSequenceId != EventSequenceId.Log)
        {
            sb.AppendLine($"{Indent(1)}sequence {definition.EventSequenceId.Value}");
        }

        // NoAutoMap directive at projection level - output if AutoMap is explicitly disabled
        if (definition.AutoMap == AutoMap.Disabled)
        {
            sb.AppendLine($"{Indent(1)}no automap");
        }

        // All/Every block - only output if it has meaningful content
        // Don't output if it only has 'exclude children' directive without any other content
        var hasEveryContent = definition.FromEvery.Properties.Count > 0 || definition.FromEvery.AutoMap == AutoMap.Disabled;
        var hasNoOtherBlocks = definition.From.Count == 0 && definition.Join.Count == 0 && definition.Children.Count == 0;
        if (hasEveryContent || hasNoOtherBlocks)
        {
            if (definition.SubscribesToAllEvents)
            {
                GenerateAllBlock(sb, definition.FromEvery, 1);
            }
            else
            {
                GenerateEveryBlock(sb, definition.FromEvery, 1);
            }
        }

        var readModelSchema = readModelDefinition.GetSchemaForLatestGeneration();

        // On event blocks
        foreach (var kv in definition.From)
        {
            GenerateOnEventBlock(sb, kv.Key.Id.Value, kv.Value, 1, readModelSchema);
        }

        // Join blocks - need to group by OnProperty to reconstruct original join blocks
        foreach (var group in definition.Join.GroupBy(kv => kv.Value.On))
        {
            var joins = group.ToList();

            GenerateJoinBlock(sb, joins[0].Key.Id.Value, group.Key.Path, joins, 1);
        }

        // Children blocks
        foreach (var kv in definition.Children)
        {
            GenerateChildrenBlock(sb, kv.Key, kv.Value, definition.AutoMap, 1, readModelSchema);
        }

        // Nested blocks
        foreach (var kv in definition.Nested ?? new Dictionary<PropertyPath, ChildrenDefinition>())
        {
            GenerateNestedBlock(sb, kv.Key, kv.Value, definition.AutoMap, 1, readModelSchema);
        }

        // RemovedWith blocks
        foreach (var kv in definition.RemovedWith)
        {
            GenerateRemovedWithBlock(sb, kv.Key.Id.Value, kv.Value, 1);
        }

        // RemovedWithJoin blocks
        foreach (var kv in definition.RemovedWithJoin)
        {
            GenerateRemovedWithJoinBlock(sb, kv.Key.Id.Value, kv.Value, 1);
        }

        var result = sb.ToString();
        return result.EndsWith('\n') ? result : result + '\n';
    }

    static string Indent(int level) => string.Concat(Enumerable.Repeat(Tab, level));

    static string EscapeIfKeyword(string identifier)
    {
        var lowerIdentifier = identifier.ToLowerInvariant();
        return Keywords.All.Contains(lowerIdentifier) ? $"@{identifier}" : identifier;
    }

    static string EscapePropertyPath(string path)
    {
        // The Screenplay projection grammar only recognizes a single leading '@' escape on the whole target -
        // a '.$eventContext.eventType.id'-style dynamic dictionary-key segment is not itself a keyword position
        // and must not be escaped mid-path, or the generated declaration fails to re-parse. Only the first
        // segment can collide with a reserved keyword in a way that needs escaping.
        var segments = path.Split('.');
        segments[0] = EscapeIfKeyword(segments[0]);
        return string.Join('.', segments);
    }

    static string ConvertConstantKeyForOutput(string keyExpression)
    {
        // Convert $value(some value) to literal "some value"
        var innerValue = keyExpression[(WellKnownExpressions.Value.Length + 1)..^1];
        return $"literal \"{innerValue}\"";
    }

    void GenerateEveryBlock(StringBuilder sb, FromEveryDefinition every, int indent)
    {
        GenerateAllEventMappings(sb, "every", every, indent);

        if (!every.IncludeChildren)
        {
            sb.AppendLine($"{Indent(indent + 1)}exclude children");
        }
    }

    void GenerateAllBlock(StringBuilder sb, FromEveryDefinition all, int indent) => GenerateAllEventMappings(sb, "all", all, indent);

    void GenerateAllEventMappings(StringBuilder sb, string keyword, FromEveryDefinition all, int indent)
    {
        sb.AppendLine($"{Indent(indent)}{keyword}");

        // NoAutoMap directive - only output if disabled (since enabled is now the default)
        if (all.AutoMap == AutoMap.Disabled)
        {
            sb.AppendLine($"{Indent(indent + 1)}no automap");
        }

        foreach (var kv in all.Properties)
        {
            GeneratePropertyMapping(sb, kv.Key, kv.Value, indent + 1);
        }
    }

    void GenerateOnEventBlock(StringBuilder sb, string eventTypeName, FromDefinition from, int indent, JsonSchema schema)
    {
        if (from.UpdateOnly)
        {
            sb.AppendLine($"{Indent(indent)}// update only: not expressible in the projection declaration language");
        }

        // Determine if we should use inline key syntax or block key syntax
        // Use inline syntax for simple keys
        // Use block syntax for composite keys or when other content exists
        var hasCompositeKey = from.Key.IsSet() && from.Key.Value.StartsWith($"{WellKnownExpressions.Composite}(", StringComparison.Ordinal) && from.Key.Value.EndsWith(')');
        var hasConstantKey = from.Key.IsSet() && from.Key.Value.StartsWith($"{WellKnownExpressions.Value}(", StringComparison.Ordinal) && from.Key.Value.EndsWith(')');
        var isDefaultKey = from.Key.IsSet() && from.Key.Value == WellKnownExpressions.EventSourceId;
        var hasFlatCompositeKey = from.Key.IsSet() && FlatCompositeKeyExpression.IsFlatComposite(from.Key.Value);
        var useInlineKey = from.Key.IsSet() && !hasCompositeKey && !hasFlatCompositeKey && !isDefaultKey;

        // Build from statement with optional inline key (skip if it's the default $eventSourceId)
        if (useInlineKey)
        {
            var keyOutput = hasConstantKey ? ConvertConstantKeyForOutput(from.Key.Value) : from.Key.Value;
            sb.AppendLine($"{Indent(indent)}from {eventTypeName} key {keyOutput}");
        }
        else
        {
            sb.AppendLine($"{Indent(indent)}from {eventTypeName}");
        }

        // Composite key directive (always in block)
        if (hasCompositeKey)
        {
            var parsed = CompositeKeyExpression.Parse(from.Key.Value);
            var typeName = parsed.TypeName ?? CompositeKeyTypeName.From(schema);
            sb.AppendLine($"{Indent(indent + 1)}key {typeName}");
            foreach (var (property, expression) in parsed.Mappings)
            {
                sb.AppendLine($"{Indent(indent + 2)}{EscapePropertyPath(property)} = {ConvertExpressionForOutput(expression)}");
            }
        }

        if (hasFlatCompositeKey)
        {
            GenerateFlatCompositeKeyParts(sb, from.Key.Value, indent + 1);
        }

        // Parent key if present (skip if it's the default $eventSourceId)
        if (from.ParentKey?.IsSet() == true && from.ParentKey.Value != WellKnownExpressions.EventSourceId)
        {
            sb.AppendLine($"{Indent(indent + 1)}parent {ConvertExpressionForOutput(from.ParentKey.Value)}");
        }

        // Property mappings - filter out redundant mappings when they would be handled by automap
        // Only output explicit mappings where the target property name differs from the source expression
        foreach (var kv in from.Properties)
        {
            GeneratePropertyMapping(sb, kv.Key, kv.Value, indent + 1);
        }
    }

    void GenerateJoinBlock(StringBuilder sb, string joinName, string onProperty, List<KeyValuePair<EventType, JoinDefinition>> joins, int indent)
    {
        sb.AppendLine($"{Indent(indent)}join {joinName} on {onProperty}");

        foreach (var kv in joins)
        {
            var eventType = kv.Key.Id.Value;
            var join = kv.Value;

            sb.AppendLine($"{Indent(indent + 1)}with {eventType}");
            if (join.AutoMap == AutoMap.Disabled)
            {
                sb.AppendLine($"{Indent(indent + 2)}no automap");
            }
            else if (join.AutoMap == AutoMap.Enabled)
            {
                sb.AppendLine($"{Indent(indent + 2)}automap");
            }

            // Property mappings - filter out redundant mappings when automap is enabled
            foreach (var prop in join.Properties)
            {
                GeneratePropertyMapping(sb, prop.Key, prop.Value, indent + 2);
            }
        }
    }

    void GenerateChildrenBlock(StringBuilder sb, PropertyPath collectionName, ChildrenDefinition children, AutoMap parentAutoMap, int indent, JsonSchema parentSchema)
    {
        // Determine the effective AutoMap for this children block
        // If the children block has AutoMap set to Inherit, use the parent's setting
        // Otherwise use the children's own AutoMap setting
        var effectiveAutoMap = children.AutoMap == AutoMap.Inherit ? parentAutoMap : children.AutoMap;

        sb.AppendLine($"{Indent(indent)}children {collectionName.Path} identified by {children.IdentifiedBy.Path}");
        var itemSchema = parentSchema.Properties.TryGetValue(collectionName.Path, out var collection)
            ? collection.Item?.ActualSchema ?? parentSchema
            : parentSchema;
        GenerateBlockBody(sb, children, effectiveAutoMap, parentAutoMap, indent, itemSchema);
    }

    /// <summary>
    /// Generate a nested block.
    /// </summary>
    /// <param name="sb">The <see cref="StringBuilder"/> to append to.</param>
    /// <param name="property">The property the nested object sits on.</param>
    /// <param name="nested">The <see cref="ChildrenDefinition"/> holding the nested block's content.</param>
    /// <param name="parentAutoMap">The enclosing block's <see cref="AutoMap"/> setting.</param>
    /// <param name="indent">The indent level to write at.</param>
    /// <param name="parentSchema">The schema containing the nested property.</param>
    /// <remarks>
    /// A nested block is stored as a <see cref="ChildrenDefinition"/> with an unset IdentifiedBy - there is one
    /// object, so there is nothing to identify it by - which is the only difference from a children block.
    /// </remarks>
    void GenerateNestedBlock(StringBuilder sb, PropertyPath property, ChildrenDefinition nested, AutoMap parentAutoMap, int indent, JsonSchema parentSchema)
    {
        var effectiveAutoMap = nested.AutoMap == AutoMap.Inherit ? parentAutoMap : nested.AutoMap;
        var nestedSchema = parentSchema.Properties.TryGetValue(property.Path, out var nestedProperty)
            ? nestedProperty.ActualSchema
            : parentSchema;

        sb.AppendLine($"{Indent(indent)}nested {property.Path}");
        GenerateBlockBody(sb, nested, effectiveAutoMap, parentAutoMap, indent, nestedSchema, isNested: true);
    }

    void GenerateBlockBody(StringBuilder sb, ChildrenDefinition children, AutoMap effectiveAutoMap, AutoMap parentAutoMap, int indent, JsonSchema schema, bool isNested = false)
    {
        // NoAutoMap directive - only output if disabled and different from parent
        if (effectiveAutoMap == AutoMap.Disabled && parentAutoMap != AutoMap.Disabled)
        {
            sb.AppendLine($"{Indent(indent + 1)}no automap");
        }
        else if (effectiveAutoMap == AutoMap.Enabled && parentAutoMap != AutoMap.Enabled)
        {
            sb.AppendLine($"{Indent(indent + 1)}automap");
        }

        if (!isNested && children.Ordering is { } ordering && !ordering.IsAppend())
        {
            var instruction = ordering.Placement == Cratis.Chronicle.Changes.ChildrenPlacement.Prepend
                ? "insert first"
                : $"sort by {ordering.SortBy.Path} {(ordering.Direction == Cratis.Chronicle.Changes.SortDirection.Descending ? "descending" : "ascending")}";
            sb.AppendLine($"{Indent(indent + 1)}{instruction}");
        }

        // FromEvery for children
        if (children.All.Properties.Count > 0)
        {
            GenerateEveryBlock(sb, children.All, indent + 1);
        }

        // Child on event blocks
        foreach (var kv in children.From)
        {
            GenerateOnEventBlock(sb, kv.Key.Id.Value, kv.Value, indent + 1, schema);
        }

        // Child join blocks - need to group by OnProperty to reconstruct original join blocks
        foreach (var group in children.Join.GroupBy(kv => kv.Value.On))
        {
            var joins = group.ToList();

            GenerateJoinBlock(sb, joins[0].Key.Id.Value, group.Key.Path, joins, indent + 1);
        }

        // Nested children
        foreach (var kv in children.Children)
        {
            GenerateChildrenBlock(sb, kv.Key, kv.Value, effectiveAutoMap, indent + 1, schema);
        }

        // Nested blocks
        foreach (var kv in children.Nested ?? new Dictionary<PropertyPath, ChildrenDefinition>())
        {
            GenerateNestedBlock(sb, kv.Key, kv.Value, effectiveAutoMap, indent + 1, schema);
        }

        // RemovedWith blocks
        foreach (var kv in children.RemovedWith)
        {
            // A nested object has no instance to remove; clearing its content uses the keyless form.
            if (isNested && !kv.Value.Key.IsSet() && kv.Value.ParentKey is null)
            {
                sb.AppendLine($"{Indent(indent + 1)}clear with {kv.Key.Id.Value}");
                continue;
            }

            GenerateRemovedWithBlock(sb, kv.Key.Id.Value, kv.Value, indent + 1);
        }

        // RemovedWithJoin blocks
        foreach (var kv in children.RemovedWithJoin)
        {
            GenerateRemovedWithJoinBlock(sb, kv.Key.Id.Value, kv.Value, indent + 1);
        }
    }

    void GenerateRemovedWithBlock(StringBuilder sb, string eventTypeName, RemovedWithDefinition removedWith, int indent)
    {
        sb.Append($"{Indent(indent)}remove with {eventTypeName}");

        if (removedWith.Key.IsSet() && FlatCompositeKeyExpression.IsFlatComposite(removedWith.Key.Value))
        {
            sb.AppendLine();
            GenerateFlatCompositeKeyParts(sb, removedWith.Key.Value, indent + 1);
        }
        else if (removedWith.Key.IsSet())
        {
            // Inline key
            var keyOutput = removedWith.Key.Value.StartsWith($"{WellKnownExpressions.Value}(", StringComparison.Ordinal) && removedWith.Key.Value.EndsWith(')')
                ? ConvertConstantKeyForOutput(removedWith.Key.Value)
                : removedWith.Key.Value;
            sb.AppendLine($" key {keyOutput}");
        }
        else
        {
            sb.AppendLine();
        }

        if (removedWith.ParentKey?.IsSet() == true)
        {
            sb.AppendLine($"{Indent(indent + 1)}parent {ConvertExpressionForOutput(removedWith.ParentKey.Value)}");
        }
    }

    void GenerateFlatCompositeKeyParts(StringBuilder sb, string expression, int indent)
    {
        sb.AppendLine($"{Indent(indent)}key");
        foreach (var (property, value) in FlatCompositeKeyExpression.Parse(expression).Parts)
        {
            sb.AppendLine($"{Indent(indent + 1)}{EscapePropertyPath(property)} = {ConvertExpressionForOutput(value)}");
        }
    }

    void GenerateRemovedWithJoinBlock(StringBuilder sb, string eventTypeName, RemovedWithJoinDefinition removedWithJoin, int indent)
    {
        sb.Append($"{Indent(indent)}remove via join on {eventTypeName}");

        if (removedWithJoin.Key.IsSet())
        {
            var keyOutput = removedWithJoin.Key.Value.StartsWith($"{WellKnownExpressions.Value}(", StringComparison.Ordinal) && removedWithJoin.Key.Value.EndsWith(')')
                ? ConvertConstantKeyForOutput(removedWithJoin.Key.Value)
                : removedWithJoin.Key.Value;
            sb.AppendLine($" key {keyOutput}");
        }
        else
        {
            sb.AppendLine();
        }
    }

    void GeneratePropertyMapping(StringBuilder sb, PropertyPath property, string expression, int indent)
    {
        // Skip 'id' or 'Id' property as it's implicitly set
        if (property.Path.Equals("id", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var propertyName = EscapePropertyPath(property.Path);

        var normalizedExpression = NormalizeExpression(expression);

        // Check for arithmetic operations from C# projections ($add, $subtract)
        if (normalizedExpression.StartsWith($"{WellKnownExpressions.Add}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var innerExpression = normalizedExpression[(WellKnownExpressions.Add.Length + 1)..^1];
            sb.AppendLine($"{Indent(indent)}add {propertyName} by {ArithmeticOperand.Format(innerExpression, ConvertExpressionForOutput)}");
            return;
        }

        if (normalizedExpression.StartsWith($"{WellKnownExpressions.Subtract}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var innerExpression = normalizedExpression[(WellKnownExpressions.Subtract.Length + 1)..^1];
            sb.AppendLine($"{Indent(indent)}subtract {propertyName} by {ArithmeticOperand.Format(innerExpression, ConvertExpressionForOutput)}");
            return;
        }

        if (normalizedExpression.StartsWith($"{WellKnownExpressions.SetOnce}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var source = normalizedExpression[(WellKnownExpressions.SetOnce.Length + 1)..^1];
            sb.AppendLine($"{Indent(indent)}set once {propertyName} = {(source == WellKnownExpressions.Null ? "null" : ConvertExpressionForOutput(source))}");
            return;
        }

        if (normalizedExpression == WellKnownExpressions.Remove)
        {
            sb.AppendLine($"{Indent(indent)}remove {propertyName}");
            return;
        }

        // Parse the expression to determine the operation type from projection declaration language
        if (normalizedExpression == WellKnownExpressions.Increment)
        {
            sb.AppendLine($"{Indent(indent)}increment {propertyName}");
        }
        else if (normalizedExpression == WellKnownExpressions.Decrement)
        {
            sb.AppendLine($"{Indent(indent)}decrement {propertyName}");
        }
        else if (normalizedExpression == WellKnownExpressions.Count)
        {
            sb.AppendLine($"{Indent(indent)}count {propertyName}");
        }
        else if (normalizedExpression == WellKnownExpressions.Null)
        {
            // A clear is its own statement rather than an assignment of the null literal. The language still
            // accepts 'property = null' and compiles it to the same mapping, but taking a value away is not the
            // same act as assigning one, so this is what a clear round-trips as.
            sb.AppendLine($"{Indent(indent)}clear {propertyName}");
        }
        else
        {
            sb.AppendLine($"{Indent(indent)}{propertyName} = {ConvertExpressionForOutput(normalizedExpression)}");
        }
    }

    string ConvertExpressionForOutput(string expression)
    {
        var normalizedExpression = NormalizeExpression(expression);

        // Convert $add(expression) wrapper - this comes from C# projections
        if (normalizedExpression.StartsWith($"{WellKnownExpressions.Add}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var innerExpression = normalizedExpression[(WellKnownExpressions.Add.Length + 1)..^1];
            return ConvertExpressionForOutput(innerExpression);
        }

        // Convert $subtract(expression) wrapper - this comes from C# projections
        if (normalizedExpression.StartsWith($"{WellKnownExpressions.Subtract}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var innerExpression = normalizedExpression[(WellKnownExpressions.Subtract.Length + 1)..^1];
            return ConvertExpressionForOutput(innerExpression);
        }

        // Convert $eventContext(property) to $eventContext.property
        if (normalizedExpression.StartsWith($"{WellKnownExpressions.EventContext}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var property = normalizedExpression[(WellKnownExpressions.EventContext.Length + 1)..^1];
            return $"{WellKnownExpressions.EventContext}.{property}";
        }

        // Convert $causedBy(property) to $causedBy.property
        if (normalizedExpression.StartsWith($"{WellKnownExpressions.CausedBy}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var property = normalizedExpression[10..^1];
            return $"{WellKnownExpressions.CausedBy}.{property}";
        }

        // Handle plain $causedBy
        if (normalizedExpression.Equals(WellKnownExpressions.CausedBy, StringComparison.Ordinal))
        {
            return WellKnownExpressions.CausedBy;
        }

        // In an expression position - a key, a parent key, an 'add by' operand - the clear expression has no
        // statement of its own to become, so it renders as the null literal. A property mapping never reaches
        // here: GeneratePropertyMapping emits 'clear <property>' before delegating. This has to precede the
        // catch-all that passes anything containing '$' through untouched, which would emit the raw expression.
        if (normalizedExpression.Equals(WellKnownExpressions.Null, StringComparison.Ordinal))
        {
            return "null";
        }

        // Convert C# boolean ToString() to projection declaration language format
        if (normalizedExpression.Equals("True", StringComparison.Ordinal))
        {
            return "true";
        }
        if (normalizedExpression.Equals("False", StringComparison.Ordinal))
        {
            return "false";
        }

        // Convert empty string (C# null representation) to projection declaration language null
        if (string.IsNullOrEmpty(normalizedExpression))
        {
            return "null";
        }

        // String literals already have quotes from Compiler - return as-is
        if (normalizedExpression.StartsWith('\"') && normalizedExpression.EndsWith('\"'))
        {
            return normalizedExpression;
        }

        // Convert $value(innerValue) back to literal "innerValue" syntax for round-tripping
        if (normalizedExpression.StartsWith($"{WellKnownExpressions.Value}(", StringComparison.Ordinal) && normalizedExpression.EndsWith(')'))
        {
            var innerValue = normalizedExpression[(WellKnownExpressions.Value.Length + 1)..^1];
            return $"literal \"{innerValue}\"";
        }

        // Numeric literals
        if (LiteralExpressionResolver.TryRead(normalizedExpression, out var literal) && literal is long or decimal or double)
        {
            return normalizedExpression;
        }

        // Event context, template expressions, etc.
        if (normalizedExpression.Contains('$') || normalizedExpression.Contains('`'))
        {
            return normalizedExpression;
        }

        // Property paths and simple names - check if they're keywords and escape if needed
        var parts = normalizedExpression.Split(['.']);
        var escapedParts = parts.Select(part => Keywords.All.Contains(part.ToLowerInvariant()) ? $"@{part}" : part).ToArray();
        return string.Join('.', escapedParts);
    }

    string NormalizeExpression(string expression)
    {
        if (expression.StartsWith("+=", StringComparison.Ordinal))
        {
            return $"{WellKnownExpressions.Add}({expression[2..].Trim()})";
        }

        if (expression.StartsWith("-=", StringComparison.Ordinal))
        {
            return $"{WellKnownExpressions.Subtract}({expression[2..].Trim()})";
        }

        if (expression.Equals("increment", StringComparison.Ordinal))
        {
            return WellKnownExpressions.Increment;
        }

        if (expression.Equals("decrement", StringComparison.Ordinal))
        {
            return WellKnownExpressions.Decrement;
        }

        if (expression.Equals("count", StringComparison.Ordinal))
        {
            return WellKnownExpressions.Count;
        }

        return expression;
    }
}
