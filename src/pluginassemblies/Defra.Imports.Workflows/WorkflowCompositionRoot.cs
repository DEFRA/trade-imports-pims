namespace Defra.Imports.Workflows
{
    using System;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Application.FieldMapping;
    using Defra.Imports.Application.FetchXml;
    using Defra.Imports.Application.ImporterNotifications;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.PlaceOfOrigin;
    using Defra.Imports.Application.RiskAssessments;
    using Defra.Imports.Dataverse.Contexts;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.Infrastructure.DependencyInjection;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Workflows.Autonumber;
    using Defra.Imports.Workflows.ImportApplication;
    using Defra.Imports.Workflows.ImporterNotification;
    using Defra.Imports.Workflows.MatchRecord;
    using Defra.Imports.Workflows.Utils;
    using Defra.Imports.Xrm.Workflows;

    /// <summary>Owns registration metadata shared by new workflow activity handlers.</summary>
    internal static class WorkflowCompositionRoot
    {
        private static readonly Lazy<PluginContainer> RootValue = new Lazy<PluginContainer>(BuildRoot);

        /// <summary>Gets the immutable registration root for this deployment head.</summary>
        internal static PluginContainer Root => RootValue.Value;

        private static PluginContainer BuildRoot()
        {
            var root = new PluginContainer();

            // Activities are host-created, so only their handlers are registered here.
            root.AddInspectionRequirements();
            root.Register<DetermineInspectionRequirementHandler>();
            root.Register<InspectionPlaceOfOriginChangeHandler>();

            root.Register<AssociateImportRecordToMatchRecordHandler>();

            root.Register<IncrementAutonumberHandler>();
            root.Register<DecrementAutonumberHandler>();
            root.Register<ResetAutonumberHandler>();

            root.Register<IPlaceOfOriginCounterDecrementer, PlaceOfOriginCounterDecrementer>();
            root.Register<DecrementPlaceOfOriginCountersHandler>();

            root.Register<ImportRiskLevelQueries>();
            root.Register<IRandomRiskAssessor, RandomRiskAssessor>();
            root.Register<RandomRiskAssessmentHandler>();
            root.Register<CountryCommodityRiskLevelQueries>();
            root.Register<IAutomatedRiskLevelAssigner, AutomatedRiskLevelAssigner>();
            root.Register<AutomatedRiskLevelAssignmentHandler>();
            root.Register<IRecordFieldMapper, RecordFieldMapper>();
            root.Register<IImportRecordPopulator, ImportRecordPopulator>();
            root.Register<MapFieldsFromItahcToImportRecordHandler>();
            root.Register<MapFieldsFromNotificationToImportRecordHandler>();
            root.Register<PopulateImportRecordFromITAHCHandler>();
            root.Register<PopulateImportRecordFromImporterNotificationHandler>();
            root.Register<IFetchXmlTemplateFetcher, FetchXmlTemplateFetcher>();
            root.Register<IFetchXmlRecordCounter, FetchXmlRecordCounter>();
            root.Register<CountRecordsByFetchXmlHandler>();
            root.Register<IPotentialRelatedImportRecordAssociator, PotentialRelatedImportRecordAssociator>();
            root.Register<PotentialRelatedImportRecordSearchHandler>();
            root.Register<ImporterNotificationMessageQueries>();
            root.Register<EnvironmentVariableQueries>();
            root.Register<ImporterNotificationComplementWriter>();
            root.Register<IImporterNotificationUpserter, ImporterNotificationUpserter>();
            root.Register<UpsertImporterNotificationHandler>();
            root.Register<CountryOfTransitLinkQueries>();
            root.Register<IImportRecordCountriesOfTransitPopulator, ImportRecordCountriesOfTransitPopulator>();
            root.Register<PopulateCountriesOfTransitFromNotificationHandler>();

            // The legacy workflow activities traced without timestamps.
            root.Register<ILogWriter, UntimestampedTracingLogWriter>();

            root.Register<IImportsContextFactory, ImportsContextFactory>();
            root.Register<ImportsContext>();
            return root;
        }
    }
}
