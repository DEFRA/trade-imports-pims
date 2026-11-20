namespace Defra.Imports.Application.MatchRecords
{
    using System;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class MatchRecordAssociator : IMatchRecordAssociator
    {
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="MatchRecordAssociator"/> class.</summary>
        /// <param name="service">The organisation service of the current invocation.</param>
        public MatchRecordAssociator(IOrganizationService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc/>
        public void Associate(EntityReference importRecord, EntityReference matchRecord, string relationshipName)
        {
            if (importRecord == null)
            {
                throw new ArgumentNullException(nameof(importRecord));
            }

            if (matchRecord == null)
            {
                throw new ArgumentNullException(nameof(matchRecord));
            }

            // For later investigation, preserved from the legacy activity: neither reference is checked against the
            // tables that the relationship joins (the argument reference target is a designer hint only), no entity
            // role is given so a self-referential relationship takes the platform default, and nothing checks
            // whether the records are already associated, so a repeat is left to fault in Dataverse.
            this.service.Associate(
                importRecord.LogicalName,
                importRecord.Id,
                new Relationship(relationshipName),
                new EntityReferenceCollection { matchRecord });
        }
    }
}
