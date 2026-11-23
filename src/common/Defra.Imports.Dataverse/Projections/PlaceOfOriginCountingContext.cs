namespace Defra.Imports.Dataverse.Projections
{
    using System;
    using Defra.Imports.Dataverse.Model;

    /// <summary>
    /// The values of an import application image that are needed to keep the counters of its place of origin. Use
    /// <see cref="Defra.Imports.Dataverse.Extensions.ImportApplicationExtensions.ToPlaceOfOriginCountingContext(Defra.Imports.Dataverse.Model.defraimp_importapplication)"/>
    /// to project an import application onto it.
    /// </summary>
    public sealed class PlaceOfOriginCountingContext
    {
        /// <summary>Initializes a new instance of the <see cref="PlaceOfOriginCountingContext"/> class.</summary>
        /// <param name="placeOfOriginId">The identifier of the place of origin, if any.</param>
        /// <param name="hasPrimaryItahc">Whether the import application has a primary ITAHC.</param>
        /// <param name="hasPrimaryImporterNotification">Whether the import application has a primary importer notification.</param>
        /// <param name="moveToCompletion">Whether the import application is to move to completion, if known.</param>
        /// <param name="inspectionOutcome">The outcome of the inspection, if any.</param>
        public PlaceOfOriginCountingContext(
            Guid? placeOfOriginId,
            bool hasPrimaryItahc,
            bool hasPrimaryImporterNotification,
            bool? moveToCompletion,
            defraimp_importapplication_defraimp_inspectionoutcome? inspectionOutcome)
        {
            this.PlaceOfOriginId = placeOfOriginId;
            this.HasPrimaryItahc = hasPrimaryItahc;
            this.HasPrimaryImporterNotification = hasPrimaryImporterNotification;
            this.MoveToCompletion = moveToCompletion;
            this.InspectionOutcome = inspectionOutcome;
        }

        /// <summary>Gets the identifier of the place of origin, or null if the import application has none.</summary>
        public Guid? PlaceOfOriginId { get; }

        /// <summary>Gets a value indicating whether the import application has a primary ITAHC.</summary>
        public bool HasPrimaryItahc { get; }

        /// <summary>Gets a value indicating whether the import application has a primary importer notification.</summary>
        public bool HasPrimaryImporterNotification { get; }

        /// <summary>Gets whether the import application is to move to completion, or null if that is not known.</summary>
        public bool? MoveToCompletion { get; }

        /// <summary>Gets the outcome of the inspection, or null if there is none.</summary>
        public defraimp_importapplication_defraimp_inspectionoutcome? InspectionOutcome { get; }
    }
}
