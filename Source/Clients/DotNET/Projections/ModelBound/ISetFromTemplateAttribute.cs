// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.ModelBound;

/// <summary>
/// Defines an attribute that sets a string property from a text template.
/// </summary>
public interface ISetFromTemplateAttribute : IEventBoundAttribute
{
    /// <summary>
    /// Gets the text template, without enclosing backticks.
    /// </summary>
    string Template { get; }

    /// <summary>
    /// Gets a value indicating whether the property is only assigned when it has no value yet.
    /// </summary>
    bool SetOnce => false;
}
