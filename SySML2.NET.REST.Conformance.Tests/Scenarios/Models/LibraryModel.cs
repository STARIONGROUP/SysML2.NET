// ------------------------------------------------------------------------------------------------
// <copyright file="LibraryModel.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SySML2.NET.REST.Conformance.Tests.Scenarios.Models
{
    using System;

    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Dal;

    /// <summary>
    /// The model of a second project, which the main model uses through a project usage
    /// </summary>
    /// <remarks>
    /// <code>
    /// library package &lt;lib&gt; UsedLibrary {
    ///     package &lt;usd&gt; Used;
    /// }
    /// </code>
    /// </remarks>
    public sealed class LibraryModel : StepModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="LibraryModel"/> class and builds the model in the scenario namespace
        /// </summary>
        public LibraryModel() : this(DeterministicGuid.ScenarioNamespace)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="LibraryModel"/> class and builds the model with ids derived in a namespace
        /// </summary>
        /// <param name="namespaceId">
        /// The namespace UUID that the ids are derived in, e.g. the identifier of the project the model is committed to
        /// </param>
        public LibraryModel(Guid namespaceId) : base(new ModelBuilder("library", namespaceId), "library")
        {
            this.Root = this.CreateNamed<LibraryPackage>("UsedLibrary", "lib", LibraryPackageExtensions.ToDto);
            this.Used = this.CreateNamed<Package>("Used", "usd", PackageExtensions.ToDto);
            this.OwnMember(this.Root, this.Used);
        }

        /// <summary>
        /// Gets the root library package
        /// </summary>
        public LibraryPackage Root { get; }

        /// <summary>
        /// Gets the package that the library package owns, the element whose project usage the scenario reads
        /// </summary>
        public Package Used { get; }
    }
}
