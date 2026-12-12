namespace Defra.Imports.Application.RiskAssessments
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.Constants;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.ReferenceData;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <inheritdoc/>
    public sealed class RandomRiskAssessor : IRandomRiskAssessor
    {
        private const string P1RiskLevelName = "P1";

        private readonly IOrganizationService service;
        private readonly ImportRiskLevelQueries riskLevels;
        private readonly AutonumberCounters autonumbers;
        private readonly ConfigurationParameterQueries configurationParameters;

        /// <summary>Initializes a new instance of the <see cref="RandomRiskAssessor"/> class.</summary>
        /// <param name="service">The current invocation's organisation service, used to retrieve and update the import application.</param>
        /// <param name="riskLevels">The Dataverse queries used to find the P1 risk level.</param>
        /// <param name="autonumbers">The autonumber counters, used to read and reset the import application record count.</param>
        /// <param name="configurationParameters">The Dataverse queries used to read the inspection coverage count.</param>
        public RandomRiskAssessor(
            IOrganizationService service,
            ImportRiskLevelQueries riskLevels,
            AutonumberCounters autonumbers,
            ConfigurationParameterQueries configurationParameters)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.riskLevels = riskLevels ?? throw new ArgumentNullException(nameof(riskLevels));
            this.autonumbers = autonumbers ?? throw new ArgumentNullException(nameof(autonumbers));
            this.configurationParameters = configurationParameters ?? throw new ArgumentNullException(nameof(configurationParameters));
        }

        /// <inheritdoc/>
        public void Assess(Guid importApplicationId)
        {
            var importApplication = this.service
                .Retrieve(
                    defraimp_importapplication.EntityLogicalName,
                    importApplicationId,
                    new ColumnSet(defraimp_importapplication.Fields.defraimp_importrisklevelid))
                .ToEntity<defraimp_importapplication>();

            // TODO: a missing P1 risk level fails here with a null reference, and nothing is written. This is preserved
            // from the legacy activity and should be investigated.
            var p1 = this.riskLevels.FindByName(P1RiskLevelName);
            var p1Reference = new EntityReference(p1.LogicalName, p1.Id);

            // TODO: the references are compared by object, not by value, so this is always true and an application that
            // is already P1 is assessed again, and updated if the count has been reached. This is preserved from the
            // legacy activity and should be investigated.
            if (importApplication.defraimp_importrisklevelid != p1Reference)
            {
                var currentNumberOfRecords = this.autonumbers.GetValue(InspectionConstants.ImportApplicationCounterName);
                var inspectionCoverageCount = this.GetInspectionCoverageCount();

                if (currentNumberOfRecords >= inspectionCoverageCount)
                {
                    importApplication.defraimp_importrisklevelid = p1Reference;
                    importApplication.defraimp_ImportRiskLevelStatus = defraimp_importapplication_defraimp_importrisklevelstatus.RandomInspection;
                    this.service.Update(importApplication);

                    // TODO: the application is updated before the counter is reset and there is no transaction around the
                    // two, so a failure here leaves the application flagged and the counter unreset. This is preserved
                    // from the legacy activity and should be investigated.
                    this.autonumbers.Set(InspectionConstants.ImportApplicationCounterName, 0);
                }
            }
        }

        private int GetInspectionCoverageCount()
        {
            var value = this.configurationParameters.GetConfigurationParameterValue(ConfigurationParameters.InspectionCoverageCountKey);
            if (int.TryParse(value, out var inspectionCoverageCount))
            {
                return inspectionCoverageCount;
            }

            throw new InvalidWorkflowException("Please ensure the 'Inspection Coverage Count' value is a number");
        }
    }
}
