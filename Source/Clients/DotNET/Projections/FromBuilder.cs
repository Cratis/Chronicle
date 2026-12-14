// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Serialization;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IFromBuilder{TReadModel, TEvent}"/>.
/// </summary>
/// <param name="projectionBuilder">The parent <see cref="IProjectionBuilderFor{TReadModel}"/>.</param>
/// <param name="namingPolicy">The <see cref="INamingPolicy"/> to use for converting names during serialization.</param>
/// <typeparam name="TReadModel">Read model to build for.</typeparam>
/// <typeparam name="TEvent">Event to build for.</typeparam>
/// <typeparam name="TParentBuilder">Type of parent builder.</typeparam>
public class FromBuilder<TReadModel, TEvent, TParentBuilder>(IProjectionBuilder<TReadModel, TParentBuilder> projectionBuilder, INamingPolicy namingPolicy)
    : ReadModelPropertiesBuilder<TReadModel, TEvent, IFromBuilder<TReadModel, TEvent>, TParentBuilder>(projectionBuilder, namingPolicy), IFromBuilder<TReadModel, TEvent>
        where TParentBuilder : class
{
    bool _updateOnly;

    /// <inheritdoc/>
    public IFromBuilder<TReadModel, TEvent> UpdateOnly()
    {
        _updateOnly = true;
        return this;
    }

    /// <summary>
    /// Build <see cref="FromDefinition"/> from the builder.
    /// </summary>
    /// <returns>A new instance of <see cref="FromDefinition"/>.</returns>
    internal FromDefinition Build() => new()
    {
        Properties = _propertyExpressions.ToDictionary(_ => (string)_.Key, _ => _.Value.Build()),
        Key = _keyExpression,
        ParentKey = _parentKeyExpression,
        UpdateOnly = _updateOnly
    };
}
