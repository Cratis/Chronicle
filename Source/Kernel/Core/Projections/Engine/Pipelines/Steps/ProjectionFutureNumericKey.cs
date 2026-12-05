// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Renders schema-typed numbers only if their invariant representation round-trips without rounding.
/// </summary>
internal static class ProjectionFutureNumericKey
{
    /// <summary>
    /// Checks the exact source and target numbers, without comparing through a rounded intermediate.
    /// </summary>
    /// <param name="value">The materialized number or numeric string.</param>
    /// <param name="type">The target schema type.</param>
    /// <returns>The invariant number or null if conversion is unsupported or loses precision.</returns>
    internal static string? Render(JsonElement value, Type type)
    {
        var source = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => NormalizeIntegerText(value.GetString()!),
            _ => null
        };
        if (source is null) return null;

        var encoded = Type.GetTypeCode(type) switch
        {
            TypeCode.Single => float.TryParse(source, NumberStyles.Float, CultureInfo.InvariantCulture, out var single) && float.IsFinite(single)
                ? FormatFloatingPoint(single)
                : null,
            TypeCode.Double => double.TryParse(source, NumberStyles.Float, CultureInfo.InvariantCulture, out var @double) && double.IsFinite(@double)
                ? FormatFloatingPoint(@double)
                : null,
            _ => RenderDecimalBasedNumber(source, type)
        };
        if (encoded is null) return null;

        // JSON number equality compares the exact digits and exponent, not a floating-point approximation.
        using var original = JsonDocument.Parse(source);
        using var converted = JsonDocument.Parse(encoded);
        return JsonElement.DeepEquals(original.RootElement, converted.RootElement) ? encoded : null;
    }

    static string FormatFloatingPoint<T>(T value)
        where T : IFloatingPointIeee754<T> => value == T.Zero ? "0" : value.ToString("R", CultureInfo.InvariantCulture);

    static string NormalizeIntegerText(string text) => BigInteger.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
        ? number.ToString(CultureInfo.InvariantCulture)
        : text;

    static string? RenderDecimalBasedNumber(string source, Type type)
    {
        if (!decimal.TryParse(source, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return null;
        if (type == typeof(decimal)) return number.ToString("G29", CultureInfo.InvariantCulture);
        if (decimal.Truncate(number) != number) return null;

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 =>
                ((IFormattable)Convert.ChangeType(number, type, CultureInfo.InvariantCulture)).ToString(null, CultureInfo.InvariantCulture),
            _ => null
        };
    }
}
