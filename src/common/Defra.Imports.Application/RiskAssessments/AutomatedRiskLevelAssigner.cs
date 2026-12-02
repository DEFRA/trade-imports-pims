namespace Defra.Imports.Application.RiskAssessments
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <inheritdoc/>
    public sealed class AutomatedRiskLevelAssigner : IAutomatedRiskLevelAssigner
    {
        private readonly IOrganizationService service;
        private readonly CountryCommodityRiskLevelQueries registrations;

        /// <summary>Initializes a new instance of the <see cref="AutomatedRiskLevelAssigner"/> class.</summary>
        /// <param name="service">The current invocation's organisation service, used to retrieve and update the import application.</param>
        /// <param name="registrations">The Dataverse queries used to find the risk level of a country and commodity type.</param>
        public AutomatedRiskLevelAssigner(IOrganizationService service, CountryCommodityRiskLevelQueries registrations)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));
        }

        /// <inheritdoc/>
        public void Assign(Guid importApplicationId)
        {
            var importApplication = this.service
                .Retrieve(
                    defraimp_importapplication.EntityLogicalName,
                    importApplicationId,
                    new ColumnSet(
                        defraimp_importapplication.Fields.defraimp_CountryofOriginId,
                        defraimp_importapplication.Fields.defraimp_CommodityTypeId))
                .ToEntity<defraimp_importapplication>();

            // Only these two attributes are sent, so that nothing else on the application is changed. Setting the risk
            // level to null clears it.
            var update = new defraimp_importapplication { Id = importApplication.Id };

            var country = importApplication.defraimp_CountryofOriginId;
            var commodityType = importApplication.defraimp_CommodityTypeId;
            if (country == null || commodityType == null)
            {
                update.defraimp_importrisklevelid = null;
                update.defraimp_ImportRiskLevelStatus = defraimp_importapplication_defraimp_importrisklevelstatus.UnabletoAutomaticallyRiskAssessMissingData;
            }
            else
            {
                var registration = this.registrations.Find(country.Id, commodityType.Id);
                var riskLevel = registration?.defraimp_importrisklevelid;
                if (riskLevel != null)
                {
                    update.defraimp_importrisklevelid = riskLevel;
                    update.defraimp_ImportRiskLevelStatus = defraimp_importapplication_defraimp_importrisklevelstatus.AutomaticallyRiskAssessed;
                }
                else
                {
                    // Either nothing is registered for the pair, or the registration has no risk level (which can
                    // happen after a bad data import).
                    update.defraimp_importrisklevelid = null;
                    update.defraimp_ImportRiskLevelStatus = defraimp_importapplication_defraimp_importrisklevelstatus.UnabletoAutomaticallyRiskAssessNoCorrespondingRiskLevel;
                }
            }

            this.service.Update(update);
        }
    }
}
