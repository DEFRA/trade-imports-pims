namespace Defra.Imports.Application.CountriesOfTransit
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class ImportRecordCountriesOfTransitPopulator : IImportRecordCountriesOfTransitPopulator
    {
        private const string RelationshipName = "defraimp_defraimp_importapplication_defra_country";

        private readonly CountryOfTransitLinkQueries queries;
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="ImportRecordCountriesOfTransitPopulator"/> class.</summary>
        /// <param name="queries">The Dataverse queries used to read the existing and the new countries.</param>
        /// <param name="service">The organisation service used to disassociate and associate the countries.</param>
        public ImportRecordCountriesOfTransitPopulator(CountryOfTransitLinkQueries queries, IOrganizationService service)
        {
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc/>
        public void PopulateFromNotification(EntityReference notification, EntityReference importRecord)
        {
            if (notification == null)
            {
                throw new ArgumentNullException(nameof(notification));
            }

            if (importRecord == null)
            {
                throw new ArgumentNullException(nameof(importRecord));
            }

            // The two writes are not atomic: a failure of the association leaves the import record without any of its
            // countries. This is preserved from the legacy activity and should be investigated.
            var existing = ToCountryReferences(this.queries.GetCountryIdsOfImportRecord(importRecord.Id));
            if (existing.Count > 0)
            {
                this.service.Disassociate(importRecord.LogicalName, importRecord.Id, new Relationship(RelationshipName), existing);
            }

            var wanted = ToCountryReferences(this.queries.GetCountryIdsOfNotification(notification.Id));
            if (wanted.Count > 0)
            {
                this.service.Associate(importRecord.LogicalName, importRecord.Id, new Relationship(RelationshipName), wanted);
            }
        }

        private static EntityReferenceCollection ToCountryReferences(IEnumerable<Guid> countryIds)
        {
            return new EntityReferenceCollection(
                countryIds.Select(countryId => new EntityReference(defra_country.EntityLogicalName, countryId)).ToList());
        }
    }
}
