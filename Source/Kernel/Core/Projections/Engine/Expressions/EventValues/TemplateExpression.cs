// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

/// <summary>
/// Reads the stored representation of a projection template.
/// </summary>
internal static class TemplateExpression
{
    /// <summary>
    /// Determines whether the stored value is delimited as a template.
    /// </summary>
    /// <param name="expression">The stored expression.</param>
    /// <returns>Whether the expression is a template.</returns>
    internal static bool IsTemplate(string expression) =>
        expression.Length >= 2 &&
        expression[0] == WellKnownExpressions.TemplateDelimiter[0] &&
        expression[^1] == WellKnownExpressions.TemplateDelimiter[0];

    /// <summary>
    /// Checks whether the target can store template text.
    /// </summary>
    /// <param name="target">The target schema property.</param>
    /// <returns>Whether the target is a string or nullable string.</returns>
    internal static bool IsStringTarget(JsonSchemaProperty target) =>
        (target.ActualSchema.Type & ~JsonObjectType.Null) == JsonObjectType.String;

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
