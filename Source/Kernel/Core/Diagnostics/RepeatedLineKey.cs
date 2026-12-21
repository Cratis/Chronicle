// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// The immutable, structured identity of a log entry, independent of its rendered text.
/// </summary>
internal sealed class RepeatedLineKey : IEquatable<RepeatedLineKey>
{
    /// <summary>
    /// A conservative allowance for a string's overhead, excluding its characters.
    /// </summary>
    internal const int StringOverheadBytes = 32;

    /// <summary>
    /// A conservative allowance for the key, dictionary entry, counter, arrays, string headers and boxed values.
    /// </summary>
    const int EntryOverheadBytes = 512;
    const int ArgumentOverheadBytes = 80;

    static readonly HashSet<Type> _scalarTypes =
    [
        typeof(string), typeof(Guid), typeof(decimal), typeof(Half), typeof(DateTime), typeof(DateTimeOffset),
        typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan)
    ];

    readonly Site _site;
    readonly string _template;
    readonly Argument[] _arguments;
    readonly int _hashCode;

    RepeatedLineKey(Site site, string template, Argument[] arguments, int characters)
    {
        _site = site;
        Characters = characters;
        _template = template;
        _arguments = arguments;

        HashCode hash = default;
        hash.Add(site);
        hash.Add(template);
        foreach (var argument in arguments)
        {
            hash.Add(argument);
        }

        _hashCode = hash.ToHashCode();
    }

    /// <summary>
    /// Gets the logger category.
    /// </summary>
    public string Category => _site.Category;

    /// <summary>
    /// Gets the original log level.
    /// </summary>
    public LogLevel Level => _site.Level;

    /// <summary>
    /// Gets the number of characters retained by the key, excluding the rendered message.
    /// </summary>
    public int Characters { get; }

    /// <summary>
    /// Gets a conservative estimate of the bytes retained by a tracked key, excluding the rendered message.
    /// </summary>
    public int RetainedBytes => EntryOverheadBytes + (_arguments.Length * (ArgumentOverheadBytes + (2 * StringOverheadBytes))) + (Characters * sizeof(char));

    /// <summary>
    /// Snapshots an entry's identity only when all its structured values can be safely compared and retained.
    /// </summary>
    /// <typeparam name="TState">The type of the original logging state.</typeparam>
    /// <param name="site">The logger category, event and level.</param>
    /// <param name="state">The original logging state.</param>
    /// <param name="key">The resulting key if the entry is supported.</param>
    /// <returns>Whether the entry can be tracked.</returns>
    public static bool TryCreate<TState>(Site site, TState state, [NotNullWhen(true)] out RepeatedLineKey? key)
    {
        key = null;
        if (state is not IReadOnlyList<KeyValuePair<string, object?>> { Count: > 0 } values ||
            values[^1] is not { Key: "{OriginalFormat}", Value: string template })
        {
            return false;
        }

        var characters = (long)site.Category.Length + (site.EventName?.Length ?? 0) + template.Length;
        var argumentCount = values.Count - 1;
        if (characters + argumentCount > RepeatedLineLog.MaxEntryCharacters)
        {
            return false;
        }

        var arguments = new Argument[argumentCount];
        for (var i = 0; i < arguments.Length; i++)
        {
            if (!TrySnapshot(values[i], out var argument))
            {
                return false;
            }

            characters += argument.Characters;
            if (characters > RepeatedLineLog.MaxEntryCharacters)
            {
                return false;
            }

            arguments[i] = argument;
        }

        key = new(site, template, arguments, (int)characters);
        return true;
    }

    /// <inheritdoc/>
    public bool Equals(RepeatedLineKey? other) =>
        other is not null &&
        _site == other._site &&
        _template == other._template &&
        _arguments.AsSpan().SequenceEqual(other._arguments);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is RepeatedLineKey other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _hashCode;

    static bool TrySnapshot(KeyValuePair<string, object?> entry, out Argument argument)
    {
        var (name, value) = entry;
        argument = default;
        if (string.IsNullOrEmpty(name) || name == "{OriginalFormat}")
        {
            return false;
        }

        var type = value?.GetType();
        if (type is not null && !IsSupported(type))
        {
            if (!HasSupportedConceptValue(type))
            {
                return false;
            }

            value = value!.GetConceptValue();
        }

        argument = new(name, type, Normalize(value));
        return true;
    }

    /// <summary>
    /// Preserves distinctions that CLR value equality can erase despite different structured values or renderings.
    /// </summary>
    /// <param name="value">The supported structured value.</param>
    /// <returns>The immutable value to retain.</returns>
    static object? Normalize(object? value) => value switch
    {
        float single => BitConverter.SingleToInt32Bits(single),
        double number => BitConverter.DoubleToInt64Bits(number),
        Half half => BitConverter.HalfToInt16Bits(half),
        decimal number => DecimalBits(number),
        DateTime date => date.ToBinary(),
        DateTimeOffset date => (date.Ticks, date.Offset),
        _ => value
    };

    static bool HasSupportedConceptValue(Type type)
    {
        for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (baseType.IsGenericType && baseType.GetGenericTypeDefinition() == typeof(ConceptAs<>))
            {
                var valueType = baseType.GetGenericArguments()[0];
                return IsSupported(Nullable.GetUnderlyingType(valueType) ?? valueType);
            }
        }

        return false;
    }

    static bool IsSupported(Type type) => type.IsPrimitive || type.IsEnum || _scalarTypes.Contains(type);

    static (int Low, int Middle, int High, int Flags) DecimalBits(decimal value)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(value, bits);
        return (bits[0], bits[1], bits[2], bits[3]);
    }

    /// <summary>
    /// The identity fields supplied by the logging infrastructure.
    /// </summary>
    /// <param name="Category">The logger category.</param>
    /// <param name="EventNumber">The numeric event ID.</param>
    /// <param name="EventName">The event name.</param>
    /// <param name="Level">The level of the entry.</param>
    public readonly record struct Site(string Category, int EventNumber, string? EventName, LogLevel Level);

    readonly record struct Argument(string Name, Type? Type, object? Value)
    {
        public long Characters => (long)Name.Length + (Value is string text ? text.Length : 0);
    }
}
