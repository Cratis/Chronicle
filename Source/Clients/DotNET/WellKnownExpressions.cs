// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle;

/// <summary>
/// Known expressions for projections.
/// </summary>
public static class WellKnownExpressions
{
    /// <summary>
    /// The delimiter enclosing a stored text template.
    /// </summary>
    public const string TemplateDelimiter = "`";

    /// <summary>
    /// The event source identifier expression.
    /// </summary>
    public const string EventSourceId = "$eventSourceId";

    /// <summary>
    /// The add expression.
    /// </summary>
    public const string Add = "$add";

    /// <summary>
    /// The subtract expression.
    /// </summary>
    public const string Subtract = "$subtract";

    /// <summary>
    /// The increment expression.
    /// </summary>
    public const string Increment = "$increment";

    /// <summary>
    /// The decrement expression.
    /// </summary>
    public const string Decrement = "$decrement";

    /// <summary>
    /// The event context expression.
    /// </summary>
    public const string EventContext = "$eventContext";

    /// <summary>
    /// The value expression.
    /// </summary>
    public const string Value = "$value";

    /// <summary>
    /// The count expression.
    /// </summary>
    public const string Count = "$count";

    /// <summary>
    /// The null expression - clears a scalar read model member back to no value.
    /// </summary>
    public const string Null = "$null";

    /// <summary>
    /// The composite key expression.
    /// </summary>
    public const string Composite = "$composite";

    /// <summary>
    /// The this accessor expression.
    /// </summary>
    public const string This = "$this";

    /// <summary>
    /// The identifier expression.
    /// </summary>
    public const string Id = "$id";

    /// <summary>
    /// The caused by expression.
    /// </summary>
    public const string CausedBy = "$causedBy";

    /// <summary>
    /// The event content expression, used as a dynamic dictionary key segment resolved from the event payload.
    /// </summary>
    public const string EventContent = "$eventContent";

    /// <summary>
    /// The set once expression - assigns the inner expression only when the target has no value.
    /// </summary>
    public const string SetOnce = "$setOnce";

    /// <summary>
    /// The remove expression - removes a dictionary key addressed by a dynamic key segment.
    /// </summary>
    public const string Remove = "$remove";

    /// <summary>
    /// The all expression for subscribing to all event types.
    /// </summary>
    public const string All = "$all";
}
