namespace Defra.Imports.Application.InspectionRequirements
{
    using Defra.Imports.Dataverse.Queries;

    /// <summary>
    /// Inspects every TB import application, counting it against the global counter.
    /// </summary>
    public sealed class TbInspectionStrategy : InspectionStrategy
    {
        /// <summary>Initializes a new instance of the <see cref="TbInspectionStrategy"/> class.</summary>
        /// <param name="queries">The queries used to read coverage rules.</param>
        /// <param name="configuration">The queries used to read configuration parameters.</param>
        /// <param name="updater">The updater that records the outcome.</param>
        public TbInspectionStrategy(InspectionQueries queries, ConfigurationParameterQueries configuration, InspectionRequirementUpdater updater)
            : base(queries, configuration, updater)
        {
        }

        /// <inheritdoc/>
        public override void Execute(InspectionRecord record, RiskCounterManager counters)
        {
            if (this.ValidImportApplicationTypeForInspection(record))
            {
                if (record.ImportRecordCounted != true)
                {
                    counters.IncrementGlobalCounter(record);

                    this.Updater.TbInspection(record.Id);
                }
            }
            else
            {
                this.MissingCertificateError(record);
            }
        }
    }
}
