// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Projections.Graphs;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.CodeGeneration;

/// <summary>
/// Refuses template mappings that cannot be represented in the requested client code.
/// </summary>
internal static class TemplateCodeGeneration
{
    /// <summary>
    /// Checks that all template mappings can be generated without changing their meaning.
    /// </summary>
    /// <param name="definition">The projection scope.</param>
    /// <param name="language">The requested client language.</param>
    /// <param name="style">The requested declaration style.</param>
    /// <exception cref="ProjectionCodeGenerationNotSupported">A template mapping has no corresponding API.</exception>
    internal static void EnsureSupported(ProjectionDefinition definition, ProjectionCodeLanguage language, ProjectionCodeStyle style)
    {
        if (definition.Graph is { } graph && HasGraphTemplates(graph))
        {
            throw new ProjectionCodeGenerationNotSupported(language, style, "template mappings in graph nodes or edges");
        }

        if (HasUnsupportedMappings(definition, language, style))
        {
            throw new ProjectionCodeGenerationNotSupported(language, style, "template mappings in this projection scope");
        }

        foreach (var child in definition.Children.Values.Concat(definition.Nested?.Values ?? []))
        {
            EnsureSupported(child, language, style);
        }
    }

    static bool HasGraphTemplates(GraphProjectionDefinition graph) =>
        graph.Nodes.Values.SelectMany(node => node.From.Values).Any(from => from.Properties.Values.Any(IsTemplate)) ||
        graph.Edges.Values.SelectMany(edge => edge.From.Values).Any(from => from.Properties.Values.Any(IsTemplate));

    static bool HasUnsupportedMappings(ProjectionDefinition definition, ProjectionCodeLanguage language, ProjectionCodeStyle style) =>
        definition.FromEvery.Properties.Values.Any(IsTemplate) ||
        definition.FromDerivatives.Any(derivative => derivative.From.Properties.Values.Any(IsTemplate)) ||
        FromTemplatesAreUnsupported(definition, language) ||
        JoinTemplatesAreUnsupported(definition, language, style);

    static bool FromTemplatesAreUnsupported(ProjectionDefinition definition, ProjectionCodeLanguage language) =>
        language != ProjectionCodeLanguage.CSharp && definition.From.Values.Any(from => from.Properties.Values.Any(IsTemplate));

    static bool JoinTemplatesAreUnsupported(ProjectionDefinition definition, ProjectionCodeLanguage language, ProjectionCodeStyle style) =>
        (language != ProjectionCodeLanguage.CSharp || style == ProjectionCodeStyle.ModelBound) &&
        definition.Join.Values.Any(join => join.Properties.Values.Any(IsTemplate));

    static bool IsTemplate(string expression) =>
        TemplateExpression.IsTemplate(expression) || ProjectionExpressions.OnceTemplate(expression) is not null;
}
