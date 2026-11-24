using System;
using System.Security.Cryptography;

namespace UniMutation.Worker
{
    /// <summary>
    /// Fingerprints file contents, so a later step can tell whether a file still holds the bytes it was read with.
    /// </summary>
    internal static class ContentHash
    {
        /// <summary>Lowercase hex SHA-256 of <paramref name="bytes"/>.</summary>
        public static string Sha256Hex(byte[] bytes)
        {
            return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        }
    }
}
