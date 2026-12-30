// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Security;

/// <summary>
/// Represents an implementation of <see cref="IEncryption"/>.
/// </summary>
/// <param name="ring">The <see cref="IEncryptionCertificateRing"/> holding the active and previous certificates.</param>
/// <param name="logger">The <see cref="ILogger{TCategoryName}"/> to report a dependency on a previous certificate to.</param>
[Singleton]
public class Encryption(IEncryptionCertificateRing ring, ILogger<Encryption> logger) : IEncryption
{
    /// <summary>
    /// The marker that introduces a value carrying the key id of the certificate that protected it.
    /// </summary>
    /// <remarks>
    /// A value written before Chronicle labeled its ciphertext is bare base64 and carries no marker, so a
    /// value that does not start with this is read by trying every certificate in the ring.
    /// </remarks>
    public const string KeyIdPrefix = "crk1";

    /// <summary>
    /// The marker that introduces an envelope value: a fresh AES-GCM data key protects the value and the certificate
    /// of the ring wraps that data key, so a value of any length can be protected.
    /// </summary>
    /// <remarks>
    /// Written only for a value that does not fit in a <see cref="KeyIdPrefix"/> value, so every value that fitted before
    /// is still written, and read, exactly as it was. The text after the key id is base64 of the wrapped data key length
    /// (two bytes, big endian), the wrapped data key, the nonce, the tag and the ciphertext.
    /// </remarks>
    public const string EnvelopePrefix = "crk2";

    const int NonceSize = 12;
    const int TagSize = 16;
    const int DataKeySize = 32;
    const int OaepSha256Overhead = 66;

    const char KeyIdSeparator = ':';

#if DEVELOPMENT
    const string DefaultCertificateFolder = "certificates";
    const string DefaultCertificateFileName = "encryption-cert.pfx";
    const string DefaultCertificatePassword = "chronicle-auto-generated";
#endif

    readonly Lazy<IEncryptionCertificateRing> _ring = new(() => ResolveRing(ring));
    readonly ConcurrentDictionary<string, bool> _reportedPreviousKeyIds = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return plainText;
        }

        var active = _ring.Value.Active;
        using var rsa = active.Certificate.GetRSAPublicKey() ?? throw new MissingPublicKeyInCertificate();
        var bytes = Encoding.UTF8.GetBytes(plainText);

        if (bytes.Length > (rsa.KeySize / 8) - OaepSha256Overhead)
        {
            return $"{EnvelopePrefix}{KeyIdSeparator}{active.KeyId}{KeyIdSeparator}{Convert.ToBase64String(Seal(rsa, active.KeyId, bytes))}";
        }

        var encrypted = rsa.Encrypt(bytes, RSAEncryptionPadding.OaepSHA256);

        return $"{KeyIdPrefix}{KeyIdSeparator}{active.KeyId}{KeyIdSeparator}{Convert.ToBase64String(encrypted)}";
    }

    /// <inheritdoc/>
    public string Decrypt(string encryptedText)
    {
        if (string.IsNullOrEmpty(encryptedText))
        {
            return encryptedText;
        }

        var resolved = _ring.Value;

        if (TryReadKeyId(encryptedText, out var keyId, out var cipherText))
        {
            var entry = resolved.Find(keyId) ?? throw new EncryptionCertificateNotInRing(keyId, resolved.All.Select(_ => _.KeyId));
            ReportDependencyOnPreviousCertificate(entry);

            return encryptedText.StartsWith($"{EnvelopePrefix}{KeyIdSeparator}", StringComparison.Ordinal)
                ? Encoding.UTF8.GetString(Open(entry.Certificate, keyId, Convert.FromBase64String(cipherText)))
                : DecryptWith(entry.Certificate, cipherText);
        }

        // Written before ciphertext carried a key id, so the only way to find the certificate is to try each
        // in ring order. Select is deferred, so this stops at the first one that opens it.
        var match = resolved.All
            .Select(entry => (Entry: entry, PlainText: TryDecryptWith(entry.Certificate, encryptedText)))
            .FirstOrDefault(_ => _.PlainText is not null);

        if (match.PlainText is null)
        {
            throw new ValueNotDecryptableWithAnyCertificate(resolved.All.Select(_ => _.KeyId));
        }

        ReportDependencyOnPreviousCertificate(match.Entry);

        return match.PlainText;
    }

    /// <summary>
    /// Checks whether two encrypted values were protected by the same certificate.
    /// </summary>
    /// <param name="first">The first encrypted value.</param>
    /// <param name="second">The second encrypted value.</param>
    /// <returns>True if both carry the same key id; false if they differ or either carries none.</returns>
    internal static bool IsProtectedBySameCertificate(string first, string second) =>
        TryReadKeyId(first, out var firstKeyId, out _) &&
        TryReadKeyId(second, out var secondKeyId, out _) &&
        string.Equals(firstKeyId, secondKeyId, StringComparison.OrdinalIgnoreCase);

    static bool TryReadKeyId(string value, out string keyId, out string cipherText)
    {
        keyId = string.Empty;
        cipherText = string.Empty;

        if (!value.StartsWith($"{KeyIdPrefix}{KeyIdSeparator}", StringComparison.Ordinal) &&
            !value.StartsWith($"{EnvelopePrefix}{KeyIdSeparator}", StringComparison.Ordinal))
        {
            return false;
        }

        var parts = value.Split(KeyIdSeparator, 3);
        if (parts.Length != 3)
        {
            return false;
        }

        keyId = parts[1];
        cipherText = parts[2];

        return true;
    }

    static byte[] Seal(RSA rsa, string keyId, byte[] plain)
    {
        var dataKey = RandomNumberGenerator.GetBytes(DataKeySize);
        var wrapped = rsa.Encrypt(dataKey, RSAEncryptionPadding.OaepSHA256);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];

        using (var aes = new AesGcm(dataKey, TagSize))
        {
            aes.Encrypt(nonce, plain, cipher, tag, AssociatedData(keyId));
        }

        CryptographicOperations.ZeroMemory(dataKey);

        var result = new byte[2 + wrapped.Length + NonceSize + TagSize + cipher.Length];
        result[0] = (byte)(wrapped.Length >> 8);
        result[1] = (byte)wrapped.Length;
        wrapped.CopyTo(result, 2);
        nonce.CopyTo(result, 2 + wrapped.Length);
        tag.CopyTo(result, 2 + wrapped.Length + NonceSize);
        cipher.CopyTo(result, 2 + wrapped.Length + NonceSize + TagSize);
        return result;
    }

    static byte[] Open(X509Certificate2 certificate, string keyId, byte[] sealedBytes)
    {
        using var rsa = certificate.GetRSAPrivateKey() ?? throw new MissingPrivateKeyInCertificate();

        if (sealedBytes.Length < 2)
        {
            throw new CryptographicException("The envelope is truncated.");
        }

        var wrappedLength = (sealedBytes[0] << 8) | sealedBytes[1];
        var cipherLength = sealedBytes.Length - 2 - wrappedLength - NonceSize - TagSize;
        if (cipherLength < 0)
        {
            throw new CryptographicException("The envelope is truncated.");
        }

        var dataKey = rsa.Decrypt(sealedBytes.AsSpan(2, wrappedLength).ToArray(), RSAEncryptionPadding.OaepSHA256);
        try
        {
            var plain = new byte[cipherLength];
            using var aes = new AesGcm(dataKey, TagSize);
            aes.Decrypt(
                sealedBytes.AsSpan(2 + wrappedLength, NonceSize),
                sealedBytes.AsSpan(2 + wrappedLength + NonceSize + TagSize, cipherLength),
                sealedBytes.AsSpan(2 + wrappedLength + NonceSize, TagSize),
                plain,
                AssociatedData(keyId));
            return plain;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(dataKey);
        }
    }

    static byte[] AssociatedData(string keyId) => Encoding.UTF8.GetBytes($"{EnvelopePrefix}{KeyIdSeparator}{keyId}");

    static string DecryptWith(X509Certificate2 certificate, string cipherText)
    {
        using var rsa = certificate.GetRSAPrivateKey() ?? throw new MissingPrivateKeyInCertificate();
        var decrypted = rsa.Decrypt(Convert.FromBase64String(cipherText), RSAEncryptionPadding.OaepSHA256);

        return Encoding.UTF8.GetString(decrypted);
    }

    static string? TryDecryptWith(X509Certificate2 certificate, string cipherText)
    {
        if (!certificate.HasPrivateKey)
        {
            return null;
        }

        try
        {
            return DecryptWith(certificate, cipherText);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            // This certificate is not the one that protected the value - OAEP padding does not verify, or the
            // value is not base64 at all. Neither is an error here; the caller decides what an exhausted ring means.
            return null;
        }
    }

    static IEncryptionCertificateRing ResolveRing(IEncryptionCertificateRing ring)
    {
        if (ring.IsConfigured)
        {
            return ring;
        }

#if DEVELOPMENT
        return EncryptionCertificateRing.For(LoadOrGenerateDevelopmentCertificate());
#else
        throw new EncryptionCertificateNotConfigured();
#endif
    }

#if DEVELOPMENT
    static X509Certificate2 LoadOrGenerateDevelopmentCertificate()
    {
        var certificateFolder = Path.Combine(Directory.GetCurrentDirectory(), DefaultCertificateFolder);
        var certificatePath = Path.Combine(certificateFolder, DefaultCertificateFileName);

        if (File.Exists(certificatePath))
        {
            return X509CertificateLoader.LoadPkcs12FromFile(certificatePath, DefaultCertificatePassword);
        }

        Directory.CreateDirectory(certificateFolder);

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=Chronicle Development Encryption",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                X509KeyUsageFlags.KeyEncipherment | X509KeyUsageFlags.DataEncipherment,
                critical: true));

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddYears(10));

        File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx, DefaultCertificatePassword));

        return X509CertificateLoader.LoadPkcs12FromFile(certificatePath, DefaultCertificatePassword);
    }
#endif

    void ReportDependencyOnPreviousCertificate(EncryptionCertificateRingEntry entry)
    {
        if (entry.Role != EncryptionCertificateRole.Active && _reportedPreviousKeyIds.TryAdd(entry.KeyId, true))
        {
            logger.ValueDecryptedWithPreviousCertificate(entry.KeyId);
        }
    }
}
