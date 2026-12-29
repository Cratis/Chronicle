// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Names why an append was refused, in codes that are safe to give to a caller.
/// </summary>
/// <remarks>
/// An <see cref="AppendError"/> can hold the message of any exception, so only errors declared on <see cref="AppendError"/> are named.
/// Every other error is reported as <see cref="AppendError.Unknown"/>, and its text belongs in the server log.
/// </remarks>
internal static class AppendRefusalCodes
{
    static readonly Dictionary<AppendError, string> _codes = typeof(AppendError)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(AppendError))
        .ToDictionary(field => (AppendError)field.GetValue(null)!, field => field.Name);

    /// <summary>
    /// Gets the codes for a refused append.
    /// </summary>
    /// <param name="result">The result of the append.</param>
    /// <returns>The codes, separated by commas.</returns>
    internal static string GetRefusalCodes(this AppendResult result) =>
        Combine(result.Errors, result.HasConstraintViolations, result.HasConcurrencyViolations);

    /// <summary>
    /// Gets the codes for a refused append of many events.
    /// </summary>
    /// <param name="result">The result of the append.</param>
    /// <returns>The codes, separated by commas.</returns>
    internal static string GetRefusalCodes(this AppendManyResult result) =>
        Combine(result.Errors, result.HasConstraintViolations, result.HasConcurrencyViolations);

    static string Combine(IEnumerable<AppendError> errors, bool hasConstraintViolations, bool hasConcurrencyViolations)
    {
        var codes = errors.Select(error => _codes.GetValueOrDefault(error, nameof(AppendError.Unknown)));
        if (hasConstraintViolations) codes = codes.Append("ConstraintViolation");
        if (hasConcurrencyViolations) codes = codes.Append("ConcurrencyViolation");
        return string.Join(", ", codes.DefaultIfEmpty(nameof(AppendError.Unknown)).Distinct());
    }
}
