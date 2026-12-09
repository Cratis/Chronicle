// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.ModelBound;

/// <summary>
/// Sets a string property from literal text and interpolated event values.
/// </summary>
/// <typeparam name="TEvent">The event that supplies the values.</typeparam>
/// <param name="template">The text template, without enclosing backticks.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, AllowMultiple = true)]
public sealed class SetFromTemplateAttribute<TEvent>(string template) : Attribute, IProjectionAnnotation, ISetFromTemplateAttribute
{
    /// <inheritdoc/>
    public Type EventType => typeof(TEvent);

    /// <inheritdoc/>
    public string Template { get; } = template;

    /// <inheritdoc/>
    public bool SetOnce { get; init; }
}
