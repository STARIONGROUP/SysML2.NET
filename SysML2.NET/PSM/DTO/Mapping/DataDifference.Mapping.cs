// ------------------------------------------------------------------------------------------------
// <copyright file="DataDifference.Mapping.cs" company="Starion Group S.A.">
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

    /// <summary>
    /// Maps the DataDifference response model to and from its Platform Independent Model record
    /// </summary>
    /// <remarks>
    /// The REST/HTTP PSM embeds the whole data versions that the Platform Independent Model references by identifier, so
    /// populating this model needs the referenced versions and cannot be declared through <see cref="IPimMappable{TRecord}"/>.
    /// </remarks>
    public partial class DataDifference
    {
        /// <summary>
        /// Converts this model into its Platform Independent Model record
        /// </summary>
        /// <returns>The record carrying the members that the REST/HTTP PSM models.</returns>
        public PIM.DTO.DataDifference ToPim()
        {
            return new PIM.DTO.DataDifference
            {
                BaseData = this.BaseData?.Id,
                CompareData = this.CompareData?.Id
            };
        }

        /// <summary>
        /// Populates this model from its Platform Independent Model record and the data versions that record references
        /// </summary>
        /// <param name="record">The record to read from.</param>
        /// <param name="dataVersions">The data versions among which the referenced ones are resolved.</param>
        /// <exception cref="ArgumentNullException">Thrown when the record or the data versions are <c>null</c>.</exception>
        /// <exception cref="ArgumentException">Thrown when a referenced data version is not supplied, or two data versions share an identifier.</exception>
        public void FromPim(PIM.DTO.DataDifference record, IEnumerable<PIM.DTO.DataVersion> dataVersions)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            if (dataVersions == null)
            {
                throw new ArgumentNullException(nameof(dataVersions));
            }

            var versions = dataVersions.ToDictionary(version => version.Id);

            this.BaseData = record.BaseData.HasValue ? PimMapper.MapReferenced<DataVersion, PIM.DTO.DataVersion>(record.BaseData.Value, versions) : null;
            this.CompareData = record.CompareData.HasValue ? PimMapper.MapReferenced<DataVersion, PIM.DTO.DataVersion>(record.CompareData.Value, versions) : null;
        }
    }
}
