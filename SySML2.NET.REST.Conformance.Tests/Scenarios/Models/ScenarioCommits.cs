// ------------------------------------------------------------------------------------------------
// <copyright file="ScenarioCommits.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System.Collections.Generic;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;

    /// <summary>
    /// The changes that the write scenario commits, in one sequence, to check what they send without a server
    /// </summary>
    public static class ScenarioCommits
    {
        /// <summary>
        /// Builds the elements that each commit sends, which are those that differ from the previous commit
        /// </summary>
        /// <returns>
        /// The name and the sent elements of each commit
        /// </returns>
        public static IReadOnlyList<(string Name, IReadOnlyList<DtoElement> Elements)> Build()
        {
            var commits = new List<(string Name, IReadOnlyList<DtoElement> Elements)>();
            IReadOnlyList<DtoElement> head = [];

            var root = new RootModel();
            Commit("root");

            var core = new CoreModel(root);
            Commit("core");

            var kernel = new KernelModel(root, core);
            Commit("kernel");

            _ = new KerMLUpdateModel(root, core, kernel);
            Commit("KerML update");

            var structure = new SystemsStructureModel(root);
            Commit("systems structure");

            var behavior = new SystemsBehaviorModel(root, structure);
            Commit("systems behaviour");

            _ = new SystemsUpdateModel(structure, behavior);
            Commit("systems update");

            var moves = new MoveModel(root);
            _ = new DeletionModel(root);
            Commit("content to move and delete");

            moves.Move();
            Commit("moves");

            commits.Add(("library", new LibraryModel().Builder.ToDtos()));

            return commits;

            void Commit(string name)
            {
                var model = root.Builder.ToDtos();
                commits.Add((name, ModelBuilder.Changed(head, model)));
                head = model;
            }
        }
    }
}
