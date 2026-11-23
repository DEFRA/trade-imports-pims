namespace Defra.Imports.Application.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>
    /// Reads the import application and its place of origin, as the legacy activity did, and changes nothing.
    /// </summary>
    public sealed class PlaceOfOriginCounterDecrementer : IPlaceOfOriginCounterDecrementer
    {
        private readonly PlaceOfOriginCounters counters;
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="PlaceOfOriginCounterDecrementer"/> class.</summary>
        /// <param name="counters">The place of origin counters.</param>
        /// <param name="service">The current invocation's organisation service, used to retrieve the import application.</param>
        public PlaceOfOriginCounterDecrementer(PlaceOfOriginCounters counters, IOrganizationService service)
        {
            this.counters = counters ?? throw new ArgumentNullException(nameof(counters));
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc/>
        public void Decrement(Guid importApplicationId)
        {
            var importApplication = this.service
                .Retrieve(
                    defraimp_importapplication.EntityLogicalName,
                    importApplicationId,
                    new ColumnSet(defraimp_importapplication.Fields.defraimp_PlaceofOriginid))
                .ToEntity<defraimp_importapplication>();

            // TODO: despite its name the activity decrements nothing: it reads the place of origin and discards it. An import application with no place of origin fails here with a null reference. This should be investigated, but is preserved by the refactoring.
            this.counters.Find(importApplication.defraimp_PlaceofOriginid.Id);
        }
    }
}
