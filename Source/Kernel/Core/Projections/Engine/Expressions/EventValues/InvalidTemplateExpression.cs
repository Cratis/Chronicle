// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

/// <summary>
/// An invalid or unsupported projection template expression.
/// </summary>
/// <param name="reason">Why the template could not be used.</param>
public class InvalidTemplateExpression(string reason) : Exception($"Invalid template expression: {reason}.");
