// ------------------------------------------------------------------------------------------------
// <copyright file="MergeResultMapper.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.PSM.DTO
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using SysML2.NET.Exceptions;

    /// <summary>
    /// Maps the outcome of a merge between the Platform Independent Model and the REST/HTTP PSM
    /// </summary>
    /// <remarks>
    /// Systems Modeling API and Services, Table 9 maps <c>MergeResult.mergeCommit</c> onto <c>Commit</c> and
    /// <c>MergeResult.conflict</c> onto <c>DataIdentity [0..*]</c>, so the one record spans two REST/HTTP PSM models
    /// and cannot declare a counterpart through <see cref="IPimMappable{TRecord}"/>.
    /// </remarks>
    public static class MergeResultMapper
    {
        /// <summary>
        /// Maps a Platform Independent Model merge result onto its REST/HTTP PSM outcome, resolving the records it references
        /// </summary>
        /// <param name="record">The record to map.</param>
        /// <param name="commits">The commits among which the merge commit is resolved.</param>
        /// <param name="dataIdentities">The data identities among which the conflicting ones are resolved.</param>
        /// <returns>The outcome, or <c>null</c> when the record is <c>null</c>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the commits or the data identities are <c>null</c>.</exception>
        /// <exception cref="ArgumentException">Thrown when a referenced commit or data identity is not supplied, or two supplied records share an identifier.</exception>
        /// <exception cref="IncompleteModelException">Thrown when the record holds neither alternative.</exception>
        /// <remarks>
        /// A record holding conflicts is read as unsuccessful even when it also names a commit, because Clause 7.2.3
        /// admits conflicts only for an unsuccessful merge.
        /// </remarks>
        public static MergeOutcome ToPsm(PIM.DTO.MergeResult record, IEnumerable<PIM.DTO.Commit> commits, IEnumerable<PIM.DTO.DataIdentity> dataIdentities)
        {
            if (record == null)
            {
                return null;
            }

            if (commits == null)
            {
                throw new ArgumentNullException(nameof(commits));
            }

            if (dataIdentities == null)
            {
                throw new ArgumentNullException(nameof(dataIdentities));
            }

            if (record.Conflict != null && record.Conflict.Count > 0)
            {
                var identities = dataIdentities.ToDictionary(identity => identity.Id);

                return MergeOutcome.Conflicted(record.Conflict.Select(identity => PimMapper.MapReferenced<DataIdentity, PIM.DTO.DataIdentity>(identity, identities)));
            }

            return record.MergeCommit == null
                ? throw new IncompleteModelException("A MergeResult holds either the merge commit or the conflicting data identities.")
                : MergeOutcome.Merged(PimMapper.MapReferenced<Commit, PIM.DTO.Commit>(record.MergeCommit.Value, commits.ToDictionary(commit => commit.Id)));
        }

        /// <summary>
        /// Maps a REST/HTTP PSM merge outcome onto its Platform Independent Model record
        /// </summary>
        /// <param name="outcome">The outcome to map.</param>
        /// <returns>The record, or <c>null</c> when the outcome is <c>null</c>.</returns>
        public static PIM.DTO.MergeResult ToPim(MergeOutcome outcome)
        {
            return outcome?.Match(
                mergeCommit => new PIM.DTO.MergeResult { MergeCommit = mergeCommit.Id },
                conflict => new PIM.DTO.MergeResult { Conflict = [.. conflict.Select(identity => identity.Id)] });
        }
    }
}
