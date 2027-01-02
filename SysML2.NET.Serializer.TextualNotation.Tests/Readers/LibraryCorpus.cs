// ------------------------------------------------------------------------------------------------
// <copyright file="LibraryCorpus.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Serializer.TextualNotation.Tests.Readers
{
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;

    using NUnit.Framework;

    using SysML2.NET.Serializer.TextualNotation.Readers;

    public static class LibraryCorpus
    {
        public static IEnumerable<TestCaseData> QueryFiles()
        {
            var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Library");

            foreach (var archivePath in Directory.GetFiles(folder, "*.kpar").Order())
            {
                using var archive = ZipFile.OpenRead(archivePath);

                foreach (var entry in archive.Entries.Where(entry => entry.Name.EndsWith(".kerml") || entry.Name.EndsWith(".sysml")))
                {
                    using var reader = new StreamReader(entry.Open());
                    var language = entry.Name.EndsWith(".kerml") ? TextualNotationLanguage.KerML : TextualNotationLanguage.SysML;

                    yield return new TestCaseData(reader.ReadToEnd(), language).SetArgDisplayNames(entry.Name);
                }
            }
        }

        public static IEnumerable<TestCaseData> QueryWriterBaselines()
        {
            return QuerySysMLFiles("Expected");
        }

        public static IEnumerable<TestCaseData> QueryApollo11Model()
        {
            return QuerySysMLFiles(Path.Combine("Models", "Apollo11"));
        }

        private static IEnumerable<TestCaseData> QuerySysMLFiles(string folderName)
        {
            var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, folderName);

            return Directory.GetFiles(folder, "*.sysml", SearchOption.AllDirectories)
                .Order()
                .Select(path => new TestCaseData(File.ReadAllText(path)).SetArgDisplayNames(Path.GetRelativePath(folder, path)));
        }
    }
}
