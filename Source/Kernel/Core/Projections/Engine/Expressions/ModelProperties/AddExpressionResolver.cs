// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.RegularExpressions;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Expressions.ReadModelProperties;

/// <summary>
/// Represents a <see cref="IReadModelPropertyExpressionResolver"/> for adding value on a model with the value for a property on the content of an <see cref="AppendedEvent"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="AddExpressionResolver"/> class.
/// </remarks>
/// <param name="eventValueProviderExpressionResolvers"><see cref="IEventValueProviderExpressionResolvers"/> for resolving.</param>
/// <param name="typeFormats"><see cref="ITypeFormats"/> to use for correct type conversion.</param>
public partial class AddExpressionResolver(IEventValueProviderExpressionResolvers eventValueProviderExpressionResolvers, ITypeFormats typeFormats) : IReadModelPropertyExpressionResolver
{
    [GeneratedRegex($"^\\{WellKnownExpressions.Add}\\((?<expression>{ArithmeticOperand.Pattern})\\)$", RegexOptions.Compiled | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    static partial Regex AddRegEx { get; }

    /// <summary>
    /// Tries to get the operand of the expression.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="operand">The scalar or product operand.</param>
    /// <returns>True when the expression is supported; otherwise false.</returns>
    internal static bool TryGetOperand(string expression, out string operand)
    {
        var match = AddRegEx.Match(expression);
        operand = match.Groups["expression"].Value;
        return match.Success;
    }

    /// <inheritdoc/>
    public bool CanResolve(PropertyPath targetProperty, string expression) => AddRegEx.Match(expression).Success;

    /// <inheritdoc/>
    public PropertyMapper<AppendedEvent, ExpandoObject> Resolve(PropertyPath targetProperty, JsonSchemaProperty targetPropertySchema, string expression)
    {
        var match = AddRegEx.Match(expression);
        return PropertyMappers.AddWithEventValueProvider(typeFormats, targetProperty, targetPropertySchema, ArithmeticOperand.Resolve(eventValueProviderExpressionResolvers, targetPropertySchema, match.Groups["expression"].Value));
    }
}
