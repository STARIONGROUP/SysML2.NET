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
    using System.Security.Cryptography;

    /// <summary>
    /// Mints the time-ordered identifiers given to new data
    /// </summary>
    public static class Identifier
    {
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
