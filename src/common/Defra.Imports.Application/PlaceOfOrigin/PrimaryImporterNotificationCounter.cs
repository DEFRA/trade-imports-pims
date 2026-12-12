namespace Defra.Imports.Application.PlaceOfOrigin
{
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Dataverse.Queries;

    /// <summary>
    /// Counts the import applications of each place of origin that have a primary importer notification, when TRACES is off.
    /// </summary>
    public sealed class PrimaryImporterNotificationCounter : PrimaryRecordCounter, IPrimaryImporterNotificationCounter
    {
        /// <summary>Initializes a new instance of the <see cref="PrimaryImporterNotificationCounter"/> class.</summary>
        /// <param name="configurationParameters">The queries used to read the TRACES setting.</param>
        /// <param name="counters">The place of origin counters.</param>
        public PrimaryImporterNotificationCounter(ConfigurationParameterQueries configurationParameters, PlaceOfOriginCounters counters)
            : base(configurationParameters, counters)
        {
        }

        /// <inheritdoc/>
        protected override bool CountsWhenTracesAreEnabled => false;

        /// <inheritdoc/>
        protected override bool HasPrimaryRecord(PlaceOfOriginCountingContext application)
        {
            return application.HasPrimaryImporterNotification;
        }
    }
}
