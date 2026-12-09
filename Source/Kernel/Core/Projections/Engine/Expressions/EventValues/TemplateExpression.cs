// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

/// <summary>
/// Reads the stored representation of a projection template.
/// </summary>
internal static class TemplateExpression
{
    /// <summary>The reason templates are refused in mappings shared by all events.</summary>
    internal const string EveryOrAllNotSupported = "templates are not supported in 'every' or 'all' blocks";

    /// <summary>
    /// Determines whether the stored value is delimited as a template.
    /// </summary>
    /// <param name="expression">The stored expression.</param>
    /// <returns>Whether the expression is a template.</returns>
    internal static bool IsTemplate(string expression) =>
        expression.Length >= 2 &&
        expression[0] == WellKnownExpressions.TemplateDelimiter[0] &&
        expression[^1] == WellKnownExpressions.TemplateDelimiter[0] &&
        expression.Contains("${", StringComparison.Ordinal);

    /// <summary>
    /// Checks whether the target can store template text.
    /// </summary>
    /// <param name="target">The target schema property.</param>
    /// <param name="typeFormats">The registered schema formats.</param>
    /// <returns>Whether the target is a string or nullable string.</returns>
    internal static bool IsStringTarget(JsonSchemaProperty target, ITypeFormats typeFormats) =>
        (target.ActualSchema.Type & ~JsonObjectType.Null) == JsonObjectType.String &&
        IsTextFormat(target.Format, typeFormats) && IsTextFormat(target.ActualSchema.Format, typeFormats);

    /// <summary>Checks whether a schema property produces a scalar hole value.</summary>
    /// <param name="property">The schema for the source property.</param>
    /// <param name="typeFormats">The registered schema formats.</param>
    /// <returns>Whether the source property is scalar.</returns>
    internal static bool IsScalarProperty(JsonSchemaProperty property, ITypeFormats typeFormats) =>
        (property.ActualSchema.Type & ~JsonObjectType.Null) is JsonObjectType.String or JsonObjectType.Integer or JsonObjectType.Number or JsonObjectType.Boolean &&
        IsScalarFormat(property.Format, typeFormats) && IsScalarFormat(property.ActualSchema.Format, typeFormats);

    /// <summary>Checks whether a context property produces a scalar hole value.</summary>
    /// <param name="path">The event context property path.</param>
    /// <returns>Whether the context property is scalar.</returns>
    internal static bool IsScalarContextPath(string path)
    {
        var propertyPath = new PropertyPath(path);
        if (propertyPath.LastSegment is DerivedPropertyFunctionSegment)
        {
            return true;
        }

        try
        {
            var type = propertyPath.GetPropertyInfoFor<EventContext>().PropertyType;
            while (type.IsConcept())
            {
                type = type.GetConceptValueType();
            }

            type = Nullable.GetUnderlyingType(type) ?? type;
            return CanFormatScalar(type);
        }
        catch (UnableToResolvePropertyPathOnType)
        {
            return false;
        }
    }

    /// <summary>
    /// Rejects a template in a projection key.
    /// </summary>
    /// <param name="expression">The stored key expression.</param>
    /// <exception cref="InvalidTemplateExpression">The expression cannot be used as a key.</exception>
    internal static void RefuseAsKey(string expression)
    {
        if (IsTemplate(expression))
        {
            throw new InvalidTemplateExpression("templates are not supported in keys");
        }
    }

    /// <summary>
    /// Reads the template as literal text and interpolation parts.
    /// </summary>
    /// <param name="expression">The delimited template.</param>
    /// <returns>The parts in their original order.</returns>
    /// <exception cref="InvalidTemplateExpression">The template is malformed.</exception>
    internal static IReadOnlyList<Part> Parse(string expression)
    {
        var text = expression[1..^1];
        if (text.Contains(WellKnownExpressions.TemplateDelimiter[0]))
        {
            throw new InvalidTemplateExpression("backticks are not allowed inside a template");
        }

        var parts = new List<Part>();
        var start = 0;
        while (text.IndexOf("${", start, StringComparison.Ordinal) is var open && open >= 0)
        {
            if (open > start)
            {
                parts.Add(new Text(text[start..open]));
            }

            var end = FindEnd(text, open + 2);
            var hole = text[(open + 2)..end].Trim();
            if (hole.Length == 0)
            {
                throw new InvalidTemplateExpression("a template part is empty");
            }

            parts.Add(new Hole(hole));
            start = end + 1;
        }

        if (start < text.Length)
        {
            parts.Add(new Text(text[start..]));
        }

        return parts;
    }

    /// <summary>Validates the template hole types for a stored mapping before it can process events.</summary>
    /// <param name="expression">The stored template.</param>
    /// <param name="eventSchema">The schema for the source event, when available.</param>
    /// <param name="typeFormats">The registered schema formats.</param>
    /// <exception cref="InvalidTemplateExpression">The template or a part is invalid.</exception>
    internal static void ValidateParts(string expression, JsonSchema? eventSchema, ITypeFormats typeFormats)
    {
        foreach (var hole in Parse(expression).OfType<Hole>().Select(part => part.Expression))
        {
            const string contextPrefix = $"{WellKnownExpressions.EventContext}(";
            var scalar = hole switch
            {
                _ when hole.StartsWith(contextPrefix, StringComparison.Ordinal) && hole.EndsWith(')') => IsScalarContextPath(hole[contextPrefix.Length..^1]),
                WellKnownExpressions.CausedBy => false,
                _ when new EventContentExpressionResolver().CanResolve(hole) =>
                    eventSchema?.GetSchemaPropertyForPropertyPath(new PropertyPath(hole)) is { } property && IsScalarProperty(property, typeFormats),
                _ => true
            };
            if (!scalar)
            {
                throw new InvalidTemplateExpression($"part '{hole}' must be a scalar");
            }
        }
    }

    static bool IsScalarFormat(string? format, ITypeFormats typeFormats) =>
        string.IsNullOrEmpty(format) || !typeFormats.IsKnown(format) ||
        CanFormatScalar(typeFormats.GetTypeForFormat(format));

    static bool CanFormatScalar(Type type) =>
        type == typeof(string) || type == typeof(bool) || type == typeof(char) ||
        (!typeof(IEnumerable).IsAssignableFrom(type) && typeof(IFormattable).IsAssignableFrom(type));

    static bool IsTextFormat(string? format, ITypeFormats typeFormats) =>
        string.IsNullOrEmpty(format) || !typeFormats.IsKnown(format) || typeFormats.GetTypeForFormat(format) == typeof(string);

    static int FindEnd(string text, int start)
    {
        var quoted = false;
        for (var index = start; index < text.Length; index++)
        {
            switch (text[index])
            {
                case '"':
                    quoted = !quoted;
                    break;
                case '}' when !quoted:
                    return index;
                case '{' when index > start && text[index - 1] == '$':
                    throw new InvalidTemplateExpression("nested template parts are not supported");
            }
        }

        throw new InvalidTemplateExpression("a template part is unterminated");
    }

    /// <summary>A section of a template.</summary>
    internal abstract record Part;

    /// <summary>Text to include verbatim.</summary>
    /// <param name="Value">The literal text.</param>
    internal sealed record Text(string Value) : Part;

    /// <summary>An expression to evaluate.</summary>
    /// <param name="Expression">The stored expression.</param>
    internal sealed record Hole(string Expression) : Part;
}
