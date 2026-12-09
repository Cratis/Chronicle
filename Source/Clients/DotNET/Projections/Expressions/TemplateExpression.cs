// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Serialization;

namespace Cratis.Chronicle.Projections.Engine.Expressions;

/// <summary>
/// Builds a stored text template, applying the projection naming policy to interpolated paths.
/// </summary>
/// <param name="template">Text and interpolation parts, without enclosing backticks.</param>
/// <param name="namingPolicy">The serialization naming policy for event paths.</param>
public class TemplateExpression(string template, INamingPolicy namingPolicy) : IEventValueExpression
{
    const string ContextPrefix = $"{WellKnownExpressions.EventContext}(";
    const string ValuePrefix = $"{WellKnownExpressions.Value}(";

    static readonly HashSet<string> _unchangedHoles = new(StringComparer.Ordinal)
    {
        WellKnownExpressions.EventSourceId,
        WellKnownExpressions.CausedBy,
        $"{WellKnownExpressions.CausedBy}(subject)",
        $"{WellKnownExpressions.CausedBy}(name)",
        $"{WellKnownExpressions.CausedBy}(userName)",
        WellKnownExpressions.Null,
        "true",
        "false",
        "True",
        "False"
    };

    /// <inheritdoc/>
    public PropertyExpression Build()
    {
        ArgumentNullException.ThrowIfNull(template);
        if (template.Contains(WellKnownExpressions.TemplateDelimiter[0]))
        {
            throw new ArgumentException("Backticks are not allowed inside a template", nameof(template));
        }

        var builder = new StringBuilder(WellKnownExpressions.TemplateDelimiter);
        var start = 0;
        while (template.IndexOf("${", start, StringComparison.Ordinal) is var open && open >= 0)
        {
            var end = FindEnd(template, open + 2);
            builder.Append(template.AsSpan(start, open - start)).Append("${").Append(Render(template[(open + 2)..end].Trim())).Append('}');
            start = end + 1;
        }

        builder.Append(template.AsSpan(start));
        if (start == 0)
        {
            builder.Append("${\"\"}");
        }

        return builder.Append(WellKnownExpressions.TemplateDelimiter[0]).ToString();
    }

    static bool IsUnchanged(string hole) => _unchangedHoles.Contains(hole) || IsLiteral(hole);

    static bool IsLiteral(string hole) =>
        (double.TryParse(hole, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)) ||
        (hole.Length >= 2 && hole[0] == '"' && hole[^1] == '"') ||
        (hole.StartsWith(ValuePrefix, StringComparison.Ordinal) && hole.EndsWith(')'));

    static int FindEnd(string template, int start)
    {
        var quoted = false;
        for (var index = start; index < template.Length; index++)
        {
            switch (template[index])
            {
                case '"':
                    quoted = !quoted;
                    break;
                case '}' when !quoted:
                    return index;
                case '{' when index > start && template[index - 1] == '$':
                    throw new ArgumentException("Nested template parts are not supported", nameof(template));
            }
        }

        throw new ArgumentException("A template part is unterminated", nameof(template));
    }

    string Render(string hole)
    {
        if (hole.StartsWith(ContextPrefix, StringComparison.Ordinal) && hole.EndsWith(')'))
        {
            var path = PropertyValidator.ValidateContextPropertyPath<EventContext>(hole[ContextPrefix.Length..^1]);
            return $"{ContextPrefix}{ProjectionPropertyPaths.RenderContextPath(path, namingPolicy)})";
        }

        if (IsUnchanged(hole))
        {
            return hole;
        }

        if (hole.Length == 0 || hole.StartsWith('$'))
        {
            throw new ArgumentException($"Unsupported template part '{hole}'", nameof(hole));
        }

        return ProjectionPropertyPaths.Resolve(hole, namingPolicy, ProjectionPathRole.Source);
    }
}
