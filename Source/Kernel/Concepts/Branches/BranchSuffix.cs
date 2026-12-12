// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents the suffix that separates a rehearsal's or a branch's physical storage from main's.
/// </summary>
/// <param name="Value">The actual value, without the separator.</param>
/// <remarks>
/// <para>
/// Main has no suffix, which is what keeps existing data exactly where it is. A rehearsal's suffix is its lowercased
/// name; a branch's suffix is <see cref="BranchLength"/> characters of lowercase base32 derived from its identifier,
/// so it is short, stable and safe in every database and collection name whatever the application chose as identifier.
/// </para>
/// <para>
/// The suffix is joined to a physical name with <see cref="Separator"/>: <c language="text">orders~staging</c>.
/// </para>
/// </remarks>
public record BranchSuffix(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// The character that joins a physical name and its suffix.
    /// </summary>
    public const char Separator = '~';

    /// <summary>
    /// The number of characters in a branch suffix.
    /// </summary>
    public const int BranchLength = 10;

    /// <summary>
    /// The suffix of main: none.
    /// </summary>
    public static readonly BranchSuffix None = new(string.Empty);

    /// <summary>
    /// Gets a value indicating whether this is main's suffix, which is none.
    /// </summary>
    public bool IsNone => string.IsNullOrEmpty(Value);

    /// <summary>
    /// Get the suffix of a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="BranchSuffix"/>.</returns>
    /// <exception cref="InvalidRehearsalName">The name is not a valid rehearsal name.</exception>
    public static BranchSuffix For(RehearsalName rehearsal) => new(RehearsalName.EnsureValid(rehearsal).Physical);

    /// <summary>
    /// Get the suffix of a branch, derived from its identifier.
    /// </summary>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The <see cref="BranchSuffix"/>.</returns>
    public static BranchSuffix For(BranchId id)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(BranchId.EnsureValid(id).Value));
        return new(ToBase32(hash, BranchLength));
    }

    /// <summary>
    /// Get the suffix of a branch started from an origin: the branch's own for a branch of main, and the rehearsal's
    /// followed by the branch's own for a branch of a rehearsal.
    /// </summary>
    /// <param name="origin">The <see cref="BranchOrigin"/> of the branch.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The <see cref="BranchSuffix"/>.</returns>
    /// <remarks>
    /// Combining both keeps a branch of a rehearsal apart from a branch of main with the same identifier, and says
    /// which rehearsal its storage belongs to.
    /// </remarks>
    public static BranchSuffix For(BranchOrigin origin, BranchId id) =>
        origin.IsMain ? For(id) : new($"{For(origin.Rehearsal!).Value}{Separator}{For(id).Value}");

    /// <summary>
    /// Get the suffix for an optional rehearsal: the rehearsal's, or <see cref="None"/> for main.
    /// </summary>
    /// <param name="rehearsal">The optional <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="BranchSuffix"/>.</returns>
    public static BranchSuffix ForOptional(RehearsalName? rehearsal) => rehearsal is null ? None : For(rehearsal);

    /// <summary>
    /// Apply the suffix to a physical name.
    /// </summary>
    /// <param name="name">The physical name as main has it.</param>
    /// <returns>The name unchanged for main, otherwise the name followed by the separator and the suffix.</returns>
    public string Apply(string name) => IsNone ? name : $"{name}{Separator}{Value}";

    static string ToBase32(byte[] bytes, int length)
    {
        // Lowercase base32 (RFC 4648) only holds characters every store accepts in a name.
        const string Base32Alphabet = "abcdefghijklmnopqrstuvwxyz234567";
        var result = new StringBuilder(length);
        var buffer = 0;
        var bits = 0;
        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5 && result.Length < length)
            {
                result.Append(Base32Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }

            if (result.Length == length)
            {
                break;
            }
        }

        return result.ToString();
    }
}
