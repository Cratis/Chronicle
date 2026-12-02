// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.RegularExpressions;

namespace Cratis.Chronicle.Server;

/// <summary>
/// The runtime's crash dump settings, captured without accessing the dump directory.
/// </summary>
/// <param name="Enabled">Whether the runtime is configured to write crash dumps.</param>
/// <param name="Type">The runtime's configured dump type.</param>
/// <param name="NamePattern">The runtime's configured dump name pattern.</param>
internal sealed record CrashDumpSettings(bool Enabled, string? Type, string? NamePattern)
{
    /// <summary>
    /// Gets whether the runtime is enabled and has an explicit name pattern.
    /// </summary>
    internal bool IsConfigured => Enabled && !string.IsNullOrEmpty(NamePattern);

    /// <summary>
    /// Reads the runtime crash dump environment variables.
    /// </summary>
    /// <param name="readEnvironment">Reads an environment variable by name.</param>
    /// <returns>The runtime dump settings.</returns>
    internal static CrashDumpSettings Read(Func<string, string?> readEnvironment) => new(
        readEnvironment("DOTNET_DbgEnableMiniDump") == "1",
        readEnvironment("DOTNET_DbgMiniDumpType"),
        readEnvironment("DOTNET_DbgMiniDumpName"));

    /// <summary>
    /// Derives the directory and name matcher when the configured pattern supports safe retention.
    /// </summary>
    /// <param name="directory">The absolute dump directory path.</param>
    /// <param name="matcher">The matcher for final dump names.</param>
    /// <returns>Whether the pattern supports retention.</returns>
    internal bool TryGetRetentionTarget(out string directory, out Regex matcher)
    {
        directory = string.Empty;
        matcher = null!;
        if (string.IsNullOrEmpty(NamePattern))
        {
            return false;
        }

        var directoryPart = Path.GetDirectoryName(NamePattern) ?? string.Empty;
        if (directoryPart.Contains('%') || directoryPart.Split(Path.DirectorySeparatorChar).Contains(".."))
        {
            return false;
        }

        var filePattern = Path.GetFileName(NamePattern);
        var expression = new StringBuilder(@"\A");
        var hasFixedPart = false;
        for (var index = 0; index < filePattern.Length; index++)
        {
            var character = filePattern[index];
            if (character == '%')
            {
                if (++index == filePattern.Length)
                {
                    return false;
                }

                switch (filePattern[index])
                {
                    case 'h':
                        expression.Append("[A-Za-z0-9.-]+");
                        continue;
                    case 'p':
                    case 't':
                        expression.Append("[0-9]+");
                        continue;
                    case '%':
                        break;
                    default:
                        return false;
                }
            }

            expression.Append(Regex.Escape(character.ToString()));
            hasFixedPart = true;
        }

        if (!hasFixedPart)
        {
            return false;
        }

        directory = Path.GetFullPath(directoryPart.Length == 0 ? "." : directoryPart);
        matcher = new Regex(expression.Append(@"\z").ToString(), RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);
        return true;
    }
}
