// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.ReadModelProperties;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Expressions;

/// <summary>
/// Represents an implementation of <see cref="IReadModelPropertyExpressionResolvers"/>.
/// </summary>
/// <param name="eventValueProviderExpressionResolvers"><see cref="IEventValueProviderExpressionResolvers"/> to use for value provider resolvers.</param>
/// <param name="typeFormats"><see cref="ITypeFormats"/> to use for correct type conversion.</param>
/// <param name="logger"><see cref="ILogger{T}"/> for logging.</param>
public partial class ReadModelPropertyExpressionResolvers(
    IEventValueProviderExpressionResolvers eventValueProviderExpressionResolvers,
    ITypeFormats typeFormats,
    ILogger<ReadModelPropertyExpressionResolvers> logger) : IReadModelPropertyExpressionResolvers
{
    readonly IReadModelPropertyExpressionResolver[] _resolvers =
        [
            new AddExpressionResolver(eventValueProviderExpressionResolvers, typeFormats),
            new SubtractExpressionResolver(eventValueProviderExpressionResolvers, typeFormats),
            new CountExpressionResolver(typeFormats),
            new IncrementExpressionResolver(typeFormats),
            new DecrementExpressionResolver(typeFormats),
            new RemoveExpressionResolver(),
            new SetOnceExpressionResolver(eventValueProviderExpressionResolvers),
            new SetExpressionResolver(eventValueProviderExpressionResolvers)
        ];

    /// <inheritdoc/>
    public bool CanResolve(PropertyPath targetProperty, string expression) =>
        _resolvers.Any(_ => _.CanResolve(targetProperty, expression));

    /// <inheritdoc/>
    public PropertyMapper<AppendedEvent, ExpandoObject> Resolve(PropertyPath targetProperty, JsonSchemaProperty targetPropertySchema, string expression) =>
        Resolve(targetProperty, targetPropertySchema, expression, isIdentity: false);

    /// <summary>
    /// Resolves an expression, converting it like a key when it is mapped to the identity property.
    /// </summary>
    /// <param name="targetProperty">The property to map to.</param>
    /// <param name="targetPropertySchema">The schema of the target property.</param>
    /// <param name="expression">The mapped expression.</param>
    /// <param name="isIdentity">Whether the target is the identity property.</param>
    /// <returns>The property mapper.</returns>
    internal PropertyMapper<AppendedEvent, ExpandoObject> Resolve(PropertyPath targetProperty, JsonSchemaProperty targetPropertySchema, string expression, bool isIdentity)
    {
        var resolver = Array.Find(_resolvers, _ => _.CanResolve(targetProperty, expression));
        ThrowIfUnsupportedModelPropertyExpression(targetProperty, expression, resolver);
        return resolver switch
        {
            SetExpressionResolver set when isIdentity => set.ResolveIdentity(targetProperty, targetPropertySchema, expression),
            SetOnceExpressionResolver setOnce when isIdentity => setOnce.ResolveIdentity(targetProperty, targetPropertySchema, expression),
            _ => resolver!.Resolve(targetProperty, targetPropertySchema, expression)
        };
    }

    void ThrowIfUnsupportedModelPropertyExpression(PropertyPath targetProperty, string expression, IReadModelPropertyExpressionResolver? resolver)
    {
        if (resolver == default)
        {
            logger.UnsupportedReadModelPropertyExpression(expression, targetProperty);
            throw new UnsupportedReadModelPropertyExpression(expression);
        }
    }
}
