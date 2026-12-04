// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Text;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Defines the characters accepted in client event type identifiers.
/// </summary>
internal static class EventTypeIdCharacters
{
    /// <summary>
    /// The validation message for an invalid event type identifier.
    /// </summary>
    public const string Required = "Event type identifier is required.";

    /// <summary>
    /// The validation message for an invalid event sequence identifier.
    /// </summary>
    public const string SequenceRequired = "Event sequence identifier is required.";

    /// <summary>
    /// The validation message for an invalid event type name in the create command.
    /// </summary>
    public const string NameRequired = "Event type name is required.";

    /// <summary>
    /// Determines whether an identifier is nonempty and contains only printable characters; the ordinary space is the only whitespace allowed.
    /// </summary>
    /// <param name="id">The identifier to check.</param>
    /// <returns>Whether the identifier is valid.</returns>
    public static bool IsValid(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        for (var remaining = id.AsSpan(); !remaining.IsEmpty;)
        {
            if (Rune.DecodeFromUtf16(remaining, out var rune, out var consumed) != OperationStatus.Done || !IsPrintable(rune))
            {
                return false;
            }

            remaining = remaining[consumed..];
        }

        return true;
    }

    static bool IsPrintable(Rune rune) => rune.Value == ' ' || (Rune.GetUnicodeCategory(rune) is not (
        UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.OtherNotAssigned or UnicodeCategory.PrivateUse or
        UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator) &&
        !IsInvisibleGraphic(rune.Value));

    /// <summary>
    /// Default-ignorable marks and filler letters are not caught by the category check.
    /// </summary>
    /// <param name="value">The code point.</param>
    /// <returns>Whether the code point renders as nothing.</returns>
    static bool IsInvisibleGraphic(int value) => value is
        0x034F or 0x115F or 0x1160 or (>= 0x180B and <= 0x180D) or 0x180F or 0x3164 or
        (>= 0xFE00 and <= 0xFE0F) or 0xFFA0 or (>= 0xE0100 and <= 0xE01EF);
}
