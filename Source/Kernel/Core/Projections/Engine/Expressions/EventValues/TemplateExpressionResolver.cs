// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

/// <summary>
/// Resolves a text template from literal text and scalar event values.
/// </summary>
/// <param name="innerResolvers">The resolvers used for the interpolated parts.</param>
internal class TemplateExpressionResolver(IEventValueProviderExpressionResolver[] innerResolvers) : IEventValueProviderExpressionResolver
{
    /// <inheritdoc/>
    public bool CanResolve(string expression) =>
        TemplateExpression.IsTemplate(expression) &&
        TemplateExpression.Parse(expression).OfType<TemplateExpression.Hole>().All(hole => FindResolver(hole.Expression) is not null);

    /// <inheritdoc/>
    public ValueProvider<AppendedEvent> Resolve(string expression)
    {
        var providers = TemplateExpression.Parse(expression).Select(ResolvePart).ToArray();
        return @event => string.Concat(providers.Select(provider => provider(@event)));
    }

    static string Format(object? value, string hole) => value switch
    {
        null => string.Empty,
        _ when value.IsConcept() => Format(value.GetConceptValue(), hole),
        _ => FormatScalar(value, hole)
    };

    static string FormatScalar(object value, string hole) => value switch
    {
        string text => text,
        bool boolean => boolean ? "true" : "false",
        DateTimeOffset timestamp => timestamp.ToString("O", CultureInfo.InvariantCulture),
        DateTime timestamp => timestamp.ToString("O", CultureInfo.InvariantCulture),
        char character => character.ToString(),
        IFormattable scalar => scalar.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new InvalidTemplateExpression($"part '{hole}' is not a scalar")
    };

    Func<AppendedEvent, string> ResolvePart(TemplateExpression.Part part)
    {
        if (part is TemplateExpression.Text text)
        {
            return _ => text.Value;
        }

        var hole = ((TemplateExpression.Hole)part).Expression;
        var resolver = FindResolver(hole) ?? throw new InvalidTemplateExpression($"unsupported part '{hole}'");
        var provider = resolver.Resolve(hole);
        if (resolver is EventContentExpressionResolver)
        {
            var path = new PropertyPath(hole);
            return @event => DefaultedJsonProperties.Contains(@event.Content, path) ? string.Empty : Format(provider(@event), hole);
        }

        return @event => Format(provider(@event), hole);
    }

    IEventValueProviderExpressionResolver? FindResolver(string hole) => hole.StartsWith('"')
        ? Array.Find(innerResolvers, resolver => resolver is LiteralExpressionResolver && resolver.CanResolve(hole))
        : Array.Find(innerResolvers, resolver => resolver.CanResolve(hole));
}
