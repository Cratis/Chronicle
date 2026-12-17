// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Google.Protobuf.Reflection;
using ProtoBuf.Reflection;

namespace Cratis.Chronicle.Tools.ProtoGenerator;

/// <summary>
/// Writes the canonical binary <c language="csharp">FileDescriptorSet</c> describing every Chronicle wire contract.
/// </summary>
/// <remarks>
/// This is the single artifact every Chronicle client - .NET, Kotlin, TypeScript and Elixir - ships
/// embedded in its contracts package and hands to the server on connect. Only two of those four
/// generators keep descriptors around at runtime, so producing the set once at build time is what
/// lets the server own the one and only compatibility check.
/// </remarks>
public static class DescriptorSetWriter
{
    /// <summary>
    /// The file name of the canonical descriptor set, as it is written next to the proto files and
    /// as it is embedded in every contracts package.
    /// </summary>
    public const string FileName = "chronicle.desc";

    /// <summary>
    /// Writes the descriptor set built from every proto file in a directory.
    /// </summary>
    /// <param name="protoDirectory">Directory holding the generated <c language="csharp">.proto</c> files.</param>
    /// <returns>The errors reported while parsing, empty when the set was written cleanly.</returns>
    public static Error[] Write(string protoDirectory)
    {
        var (set, errors) = Build(protoDirectory);
        if (Array.Exists(errors, _ => _.IsError))
        {
            return errors;
        }

        using var stream = new MemoryStream();
        ProtoBuf.Serializer.Serialize(stream, set);
        GeneratedFile.WriteIfChanged(Path.Combine(protoDirectory, FileName), stream.ToArray());
        return errors;
    }

    /// <summary>
    /// Builds the descriptor set from every proto file in a directory, without writing it.
    /// </summary>
    /// <param name="protoDirectory">Directory holding the <c language="csharp">.proto</c> files.</param>
    /// <param name="additionalImportPaths">Extra directories to resolve imports from.</param>
    /// <returns>The parsed set and the errors reported while parsing.</returns>
    public static (FileDescriptorSet Set, Error[] Errors) Build(string protoDirectory, params string[] additionalImportPaths)
    {
        var set = new FileDescriptorSet();
        set.AddImportPath(protoDirectory);
        Array.ForEach(additionalImportPaths, set.AddImportPath);

        // Imported protos live in subdirectories (protobuf-net/bcl.proto, google/protobuf/*.proto) and are pulled
        // in by the import statements of the files added below, so only the top-level files are added explicitly -
        // each of those is one Chronicle contracts package.
        foreach (var file in Directory.GetFiles(protoDirectory, "*.proto").Order(StringComparer.Ordinal))
        {
            set.Add(Path.GetFileName(file), includeInOutput: true);
        }

        set.Process();
        var errors = set.GetErrors();
        if (!Array.Exists(errors, _ => _.IsError))
        {
            foreach (var message in set.Files.SelectMany(_ => _.MessageTypes))
            {
                StripSyntheticOneofs(message);
            }
        }

        return (set, errors);
    }

    static void StripSyntheticOneofs(DescriptorProto message)
    {
        // Proto3 optional adds presence without changing the wire format. Do not let released peers
        // see the synthetic oneof as a change in which fields clear each other during the handshake.
        var optionalFields = message.Fields.Where(_ => _.Proto3Optional).ToArray();
        var syntheticIndexes = optionalFields.Where(_ => _.ShouldSerializeOneofIndex()).Select(_ => _.OneofIndex).Distinct().OrderDescending().ToArray();
        foreach (var field in optionalFields)
        {
            field.ResetOneofIndex();
            field.ResetProto3Optional();
        }

        foreach (var index in syntheticIndexes)
        {
            message.OneofDecls.RemoveAt(index);
            foreach (var field in message.Fields.Where(_ => _.ShouldSerializeOneofIndex() && _.OneofIndex > index))
            {
                field.OneofIndex--;
            }
        }

        foreach (var nested in message.NestedTypes)
        {
            StripSyntheticOneofs(nested);
        }
    }
}
