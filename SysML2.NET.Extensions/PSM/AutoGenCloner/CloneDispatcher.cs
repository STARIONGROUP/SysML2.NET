// ------------------------------------------------------------------------------------------------
// <copyright file="CloneDispatcher.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions.PSM
{
    using SysML2.NET.PSM.DTO;

    /// <summary>
    /// Clones a value whose declared type is a union, choosing the cloner by its runtime type
    /// </summary>
    internal static class CloneDispatcher
    {
        /// <summary>
        /// Clones the value when it is a data transfer object of the Systems Modeling API and Services
        /// </summary>
        /// <typeparam name="T">The declared type of the value.</typeparam>
        /// <param name="source">The value to clone.</param>
        /// <returns>A deep copy of the data transfer object, or the value itself when it is no such object.</returns>
        internal static T Clone<T>(T source) where T : class
        {
            object clone = source switch
            {
                Branch branch => branch.Clone(),
                BranchRequest branchRequest => branchRequest.Clone(),
                Commit commit => commit.Clone(),
                CommitRequest commitRequest => commitRequest.Clone(),
                CompositeConstraint compositeConstraint => compositeConstraint.Clone(),
                CompositeConstraintRequest compositeConstraintRequest => compositeConstraintRequest.Clone(),
                DataDifference dataDifference => dataDifference.Clone(),
                DataIdentity dataIdentity => dataIdentity.Clone(),
                DataIdentityRequest dataIdentityRequest => dataIdentityRequest.Clone(),
                DataVersion dataVersion => dataVersion.Clone(),
                DataVersionRequest dataVersionRequest => dataVersionRequest.Clone(),
                Error error => error.Clone(),
                ExternalData externalData => externalData.Clone(),
                ExternalDataRequest externalDataRequest => externalDataRequest.Clone(),
                ExternalRelationship externalRelationship => externalRelationship.Clone(),
                ExternalRelationshipRequest externalRelationshipRequest => externalRelationshipRequest.Clone(),
                PrimitiveConstraint primitiveConstraint => primitiveConstraint.Clone(),
                PrimitiveConstraintRequest primitiveConstraintRequest => primitiveConstraintRequest.Clone(),
                Project project => project.Clone(),
                ProjectRequest projectRequest => projectRequest.Clone(),
                ProjectUsage projectUsage => projectUsage.Clone(),
                ProjectUsageRequest projectUsageRequest => projectUsageRequest.Clone(),
                Query query => query.Clone(),
                QueryRequest queryRequest => queryRequest.Clone(),
                Tag tag => tag.Clone(),
                TagRequest tagRequest => tagRequest.Clone(),
                _ => source
            };

            return (T)clone;
        }
    }
}

// ------------------------------------------------------------------------------------------------
// --------THIS IS AN AUTOMATICALLY GENERATED FILE. ANY MANUAL CHANGES WILL BE OVERWRITTEN!--------
// ------------------------------------------------------------------------------------------------
