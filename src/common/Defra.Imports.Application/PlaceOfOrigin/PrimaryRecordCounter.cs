namespace Defra.Imports.Application.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.ReferenceData;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Dataverse.Queries;

    /// <summary>
    /// Keeps the health certificate counter of the places of origin of import applications in step with the primary
    /// record (an ITAHC or an importer notification) that each application has. The two kinds of primary record follow
    /// the same rules, and differ only in the record that is counted and in the value of the TRACES setting that
    /// switches the counting on, so a derived class supplies those.
    /// </summary>
    public abstract class PrimaryRecordCounter
    {
        private readonly ConfigurationParameterQueries configurationParameters;
        private readonly PlaceOfOriginCounters counters;

        /// <summary>Initializes a new instance of the <see cref="PrimaryRecordCounter"/> class.</summary>
        /// <param name="configurationParameters">The queries used to read the TRACES setting.</param>
        /// <param name="counters">The place of origin counters.</param>
        protected PrimaryRecordCounter(ConfigurationParameterQueries configurationParameters, PlaceOfOriginCounters counters)
        {
            this.configurationParameters = configurationParameters ?? throw new ArgumentNullException(nameof(configurationParameters));
            this.counters = counters ?? throw new ArgumentNullException(nameof(counters));
        }

        /// <summary>Gets a value indicating whether the records are counted when the TRACES setting is on (or when it is off).</summary>
        protected abstract bool CountsWhenTracesAreEnabled { get; }

        /// <summary>
        /// Updates the health certificate counters for a change to an import application. The TRACES setting is read
        /// first, and nothing else is read or written if it does not switch this counting on. A counter is changed
        /// with a read of its place of origin and an explicit update that holds only the counter.
        /// </summary>
        /// <param name="before">The import application before the change, or null for a Create.</param>
        /// <param name="after">The import application after the change, or null for a Delete.</param>
        public void Count(PlaceOfOriginCountingContext before, PlaceOfOriginCountingContext after)
        {
            // TODO: a missing, empty or non-Boolean setting fails the parse, whatever the change. This should be investigated, but is preserved by the refactoring.
            var tracesEnabled = bool.Parse(this.configurationParameters.GetConfigurationParameterValue(ConfigurationParameters.TracesEnabledKey));
            if (tracesEnabled != this.CountsWhenTracesAreEnabled)
            {
                return;
            }

            // A place of origin that cannot be found counts as no place of origin.
            var oldPlace = this.FindPlace(before);
            var newPlace = this.FindPlace(after);

            if (oldPlace != null && newPlace != null)
            {
                this.CountWhenThereIsAPlaceBeforeAndAfter(before, after, oldPlace, newPlace);
            }
            else if (oldPlace == null && newPlace != null)
            {
                // A place was added, so count the application if it has the record.
                if (this.HasPrimaryRecord(after))
                {
                    this.counters.IncrementHealthCertificateCounter(newPlace.Id);
                }
            }
            else if (oldPlace != null && newPlace == null && this.HasPrimaryRecord(before))
            {
                // The place was removed, so stop counting the application if it had the record.
                this.counters.DecrementHealthCertificateCounter(oldPlace.Id);
            }
        }

        /// <summary>Gets a value indicating whether an import application image has the primary record that is counted.</summary>
        /// <param name="application">The import application image.</param>
        /// <returns>True if it has the primary record.</returns>
        protected abstract bool HasPrimaryRecord(PlaceOfOriginCountingContext application);

        private void CountWhenThereIsAPlaceBeforeAndAfter(
            PlaceOfOriginCountingContext before,
            PlaceOfOriginCountingContext after,
            defraimp_placeoforigin oldPlace,
            defraimp_placeoforigin newPlace)
        {
            var hadRecord = this.HasPrimaryRecord(before);
            var hasRecord = this.HasPrimaryRecord(after);

            if (hadRecord && !hasRecord)
            {
                this.counters.DecrementHealthCertificateCounter(oldPlace.Id);
            }
            else if (!hadRecord && hasRecord)
            {
                this.counters.IncrementHealthCertificateCounter(newPlace.Id);
            }
            else if (hadRecord && hasRecord && oldPlace.Id != newPlace.Id)
            {
                // The place changed under a record that was there all along.
                this.counters.DecrementHealthCertificateCounter(oldPlace.Id);
                this.counters.IncrementHealthCertificateCounter(newPlace.Id);
            }
        }

        private defraimp_placeoforigin FindPlace(PlaceOfOriginCountingContext application)
        {
            return application?.PlaceOfOriginId != null ? this.counters.Find(application.PlaceOfOriginId.Value) : null;
        }
    }
}
