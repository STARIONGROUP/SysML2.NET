// ------------------------------------------------------------------------------------------------
// <copyright file="Identifier.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Identifiers
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Mints the time-ordered identifiers given to new data and the name-based identifiers derived from a name
    /// </summary>
    public static class Identifier
    {
        /// <summary>
        /// The name space identifier for names that are URLs (RFC 9562 §6.6)
        /// </summary>
        public static readonly Guid UrlNamespace = new("6ba7b811-9dad-11d1-80b4-00c04fd430c8");

        /// <summary>
        /// Creates a new version 7 UUID, whose leading 48 bits are the current Unix time in milliseconds
        /// </summary>
        /// <returns>A new, time-ordered <see cref="Guid"/>.</returns>
        public static Guid NewId()
        {
#if NET9_0_OR_GREATER
            return Guid.CreateVersion7();
#else
            return CreateVersion7(DateTimeOffset.UtcNow);
#endif
        }

        /// <summary>
        /// Creates a name-based version 5 UUID, the SHA-1 hash of a name space identifier and a name, as laid out by RFC 9562 §5.5
        /// </summary>
        /// <param name="namespaceIdentifier">The identifier of the name space.</param>
        /// <param name="name">The name, which is hashed in its UTF-8 encoding.</param>
        /// <returns>The <see cref="Guid"/> that every call with the same arguments returns.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="name"/> is null</exception>
        [SuppressMessage("Security", "S4790:Using weak hashing algorithms is security-sensitive", Justification = "RFC 9562 §5.5 defines the version 5 UUID with SHA-1; the hash protects nothing.")]
        public static Guid CreateVersion5(Guid namespaceIdentifier, string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            var namespaceBytes = namespaceIdentifier.ToByteArray();
            SwapByteOrder(namespaceBytes);

            byte[] hash;

            using (var algorithm = SHA1.Create())
            {
                hash = algorithm.ComputeHash([..namespaceBytes, ..Encoding.UTF8.GetBytes(name)]);
            }

            var identifier = hash[..16];
            identifier[6] = (byte)(0x50 | (identifier[6] & 0x0F));
            identifier[8] = (byte)(0x80 | (identifier[8] & 0x3F));

            SwapByteOrder(identifier);

            return new Guid(identifier);
        }

        /// <summary>
        /// Converts the first three fields of a UUID between the little-endian layout of <see cref="Guid"/> and network byte order
        /// </summary>
        /// <param name="bytes">The sixteen bytes of the UUID, which are changed in place.</param>
        private static void SwapByteOrder(byte[] bytes)
        {
            Array.Reverse(bytes, 0, 4);
            Array.Reverse(bytes, 4, 2);
            Array.Reverse(bytes, 6, 2);
        }

        /// <summary>
        /// Creates a version 7 UUID for the supplied timestamp, as laid out by RFC 9562 §5.7
        /// </summary>
        /// <param name="timestamp">The instant whose Unix time in milliseconds leads the identifier.</param>
        /// <returns>A <see cref="Guid"/> carrying the timestamp, 74 random bits, the version 7 and the variant 10.</returns>
        internal static Guid CreateVersion7(DateTimeOffset timestamp)
        {
            var milliseconds = timestamp.ToUnixTimeMilliseconds();

            var random = new byte[10];
            RandomNumberGenerator.Fill(random);

            var versionAndRandomA = (short)(0x7000 | (((random[0] << 8) | random[1]) & 0x0FFF));
            random[2] = (byte)(0x80 | (random[2] & 0x3F));

            // The (int, short, short, byte[]) constructor keeps the timestamp leading the textual and big-endian forms.
            return new Guid((int)(milliseconds >> 16), (short)(milliseconds & 0xFFFF), versionAndRandomA, random[2..]);
        }
    }
}
