namespace Defra.Imports.Application.CountriesOfTransit
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class CountriesOfTransitReplacer : ICountriesOfTransitReplacer
    {
        private const string RelationshipName = "defraimp_ImporterNotification_CountriesofTransit";

        private readonly CountryOfTransitQueries queries;
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="CountriesOfTransitReplacer"/> class.</summary>
        /// <param name="queries">The Dataverse queries used to find the existing and the new countries.</param>
        /// <param name="service">The organisation service used to disassociate and associate the countries.</param>
        public CountriesOfTransitReplacer(CountryOfTransitQueries queries, IOrganizationService service)
        {
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc/>
        public void Replace(Guid notificationId, string routeTransitingStates)
        {
            if (routeTransitingStates == null)
            {
                return;
            }

            var relationship = new Relationship(RelationshipName);

            // TODO: Disassociate and Associate are called even when there is nothing to disassociate or no country was
            // found, so Dataverse receives an empty collection. Whether it accepts one is not verified. This is
            // preserved from the legacy plug-in and should be investigated.
            var existing = this.queries.GetCountryIdsOfTransit(notificationId)
                .Select(countryId => new EntityReference(defra_country.EntityLogicalName, countryId))
                .ToList();
            this.service.Disassociate(
                defraimp_ImporterNotification.EntityLogicalName,
                notificationId,
                relationship,
                new EntityReferenceCollection(existing));

            var found = this.queries.FindCountries(routeTransitingStates.Split(','));
            this.service.Associate(
                defraimp_ImporterNotification.EntityLogicalName,
                notificationId,
                relationship,
                new EntityReferenceCollection(found.ToList()));
        }
    }
}
