// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Finds the descriptor of a gRPC method in a descriptor set the client supplied with the external service, so a capture can
/// read a service whose server has no reflection. It is the other way, beside <see cref="GrpcServerReflection"/>, to a <see cref="MethodDescriptor"/>.
/// </summary>
public static class GrpcDescriptorSet
{
    /// <summary>
    /// The most a descriptor set may be, in bytes. A schema is a few kilobytes; this guards the stored definition, not the service.
    /// </summary>
    public const int MaximumSize = 1024 * 1024;

    /// <summary>
    /// Find a gRPC method in a serialized 'google.protobuf.FileDescriptorSet'.
    /// </summary>
    /// <param name="fileDescriptorSet">The serialized set, with the files the service imports, as 'protoc --descriptor_set_out --include_imports' writes it.</param>
    /// <param name="route">The <see cref="GrpcCaptureRoute"/> naming the service and method.</param>
    /// <returns>The <see cref="MethodDescriptor"/>.</returns>
    /// <exception cref="InvalidOperationException">The set cannot be read, is missing an imported file, or has no such service or method.</exception>
    public static MethodDescriptor FindMethod(byte[] fileDescriptorSet, GrpcCaptureRoute route)
    {
        var descriptors = Build(fileDescriptorSet);
        var service = descriptors.SelectMany(_ => _.Services).FirstOrDefault(_ => _.FullName == route.Service)
            ?? throw new InvalidOperationException($"The descriptor set does not describe a service named '{route.Service}'.");
        return service.FindMethodByName(route.Method)
            ?? throw new InvalidOperationException($"The service '{route.Service}' has no method named '{route.Method}' in the descriptor set.");
    }

    /// <summary>
    /// Check that a serialized descriptor set can be read, and name the first reason it cannot.
    /// </summary>
    /// <param name="fileDescriptorSet">The serialized set.</param>
    /// <returns>The reason, or null when it can be read.</returns>
    public static string? Problem(byte[]? fileDescriptorSet)
    {
        if (fileDescriptorSet is not { Length: > 0 })
        {
            return "The descriptor set is empty.";
        }

        if (fileDescriptorSet.Length > MaximumSize)
        {
            return $"The descriptor set is {fileDescriptorSet.Length} bytes; the most allowed is {MaximumSize}.";
        }

        try
        {
            Build(fileDescriptorSet);
            return null;
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
    }

    static IReadOnlyList<FileDescriptor> Build(byte[] fileDescriptorSet)
    {
        var files = new Dictionary<string, GrpcServerReflection.FileEntry>();
        try
        {
            // A FileDescriptorSet is a message whose field 1 is each file descriptor.
            using var input = new CodedInputStream(fileDescriptorSet);
            uint tag;
            while ((tag = input.ReadTag()) != 0)
            {
                if (WireFormat.GetTagFieldNumber(tag) == 1 && WireFormat.GetTagWireType(tag) == WireFormat.WireType.LengthDelimited)
                {
                    var entry = GrpcServerReflection.FileEntry.From(input.ReadBytes());
                    files[entry.Name] = entry;
                }
                else
                {
                    input.SkipLastField();
                }
            }
        }
        catch (InvalidProtocolBufferException ex)
        {
            throw new InvalidOperationException($"The descriptor set is not a protobuf FileDescriptorSet: {ex.Message}", ex);
        }

        if (files.Count == 0)
        {
            throw new InvalidOperationException("The descriptor set is not a protobuf FileDescriptorSet: it has no files.");
        }

        foreach (var (name, wellKnown) in GrpcServerReflection.WellKnown)
        {
            if (!files.ContainsKey(name) && files.Values.Any(_ => _.Dependencies.Contains(name)))
            {
                files[name] = GrpcServerReflection.FileEntry.From(wellKnown.SerializedData);
            }
        }

        var ordered = new List<ByteString>();
        var added = new HashSet<string>();
        foreach (var name in files.Keys.ToArray())
        {
            Order(name, files, added, ordered);
        }

        try
        {
            return FileDescriptor.BuildFromByteStrings(ordered);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidProtocolBufferException)
        {
            throw new InvalidOperationException($"The descriptor set cannot be built: {ex.Message}", ex);
        }
    }

    static void Order(string name, Dictionary<string, GrpcServerReflection.FileEntry> files, HashSet<string> added, List<ByteString> ordered)
    {
        if (!added.Add(name))
        {
            return;
        }

        foreach (var dependency in files[name].Dependencies)
        {
            if (!files.ContainsKey(dependency))
            {
                throw new InvalidOperationException($"The descriptor set has '{name}' but not the '{dependency}' it imports; write it with --include_imports.");
            }

            Order(dependency, files, added, ordered);
        }

        ordered.Add(files[name].Bytes);
    }
}
