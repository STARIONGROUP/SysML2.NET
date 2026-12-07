// ------------------------------------------------------------------------------------------------
// <copyright file="SqlSchemaScripts.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Dal
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;

    /// <summary>
    /// Provides the PostgreSQL schema scripts embedded in the SysML2.NET.Dal assembly.
    /// </summary>
    public static class SqlSchemaScripts
    {
        /// <summary>
        /// The manifest resource name prefixes of the generated and the hand-written schema scripts.
        /// </summary>
        private static readonly string[] ResourcePrefixes = ["SysML2.NET.Dal.AutoGenSql.", "SysML2.NET.Dal.Sql."];

        /// <summary>
        /// Reads every embedded schema script, ordered by name so they can be applied in sequence.
        /// </summary>
        /// <returns>The scripts as (file name, SQL text) pairs, ordered ordinally by file name.</returns>
        public static IReadOnlyList<(string Name, string Sql)> GetAll()
        {
            var assembly = typeof(SqlSchemaScripts).Assembly;

            return assembly.GetManifestResourceNames()
                .SelectMany(resourceName => ResourcePrefixes
                    .Where(prefix => resourceName.StartsWith(prefix, StringComparison.Ordinal))
                    .Select(prefix => (Name: resourceName[prefix.Length..], ResourceName: resourceName)))
                .OrderBy(script => script.Name, StringComparer.Ordinal)
                .Select(script => (script.Name, ReadResource(assembly, script.ResourceName)))
                .ToList();
        }

        /// <summary>
        /// Reads the text of a manifest resource.
        /// </summary>
        /// <param name="assembly">The assembly that embeds the resource.</param>
        /// <param name="resourceName">The manifest resource name.</param>
        /// <returns>The resource text with LF line endings and without any byte-order mark.</returns>
        private static string ReadResource(Assembly assembly, string resourceName)
        {
            using var stream = assembly.GetManifestResourceStream(resourceName);
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd().Replace("\r\n", "\n");
        }
    }
}
