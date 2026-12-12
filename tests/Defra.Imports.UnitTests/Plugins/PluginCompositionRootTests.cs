namespace Defra.Imports.UnitTests.Plugins
{
    using Defra.Imports.Application.CommodityComplements;
    using Defra.Imports.Application.CommodityIdTypes;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Application.DevolvedOffices;
    using Defra.Imports.Application.IdentificationFormatting;
    using Defra.Imports.Application.ImportQueries;
    using Defra.Imports.Application.ImpTypes;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.Replacements;
    using Defra.Imports.Application.WatchLists;
    using Defra.Imports.Dataverse.Contexts;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.Infrastructure.Execution;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins;
    using Defra.Imports.Plugins.ImportApplication;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.Plugins.ImportQuery;
    using Defra.Imports.Plugins.Itahc;
    using Defra.Imports.Plugins.ParameterSetKeyDataPair;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;
    using ItahcPopulateDevolvedOfficeHandler = Defra.Imports.Plugins.Itahc.PopulateDevolvedOfficeHandler;
    using NotificationPopulateDevolvedOfficeHandler = Defra.Imports.Plugins.ImporterNotification.PopulateDevolvedOfficeHandler;

    public sealed class PluginCompositionRootTests
    {
        [Fact]
        public void Root_AccessedRepeatedly_ReturnsTheSameInstance()
        {
            Assert.Same(PluginCompositionRoot.Root, PluginCompositionRoot.Root);
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateAnimalNumberHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);
                scope.Register<ITracingService>(runtime.Tracing);

                var handler = scope.Resolve<PopulateAnimalNumberHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedCommodityComplementKeyDataApplier()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);
                scope.Register<ITracingService>(runtime.Tracing);

                var applier = scope.Resolve<ICommodityComplementKeyDataApplier>();

                Assert.IsType<CommodityComplementKeyDataApplier>(applier);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesTheItahcWatchListHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<FlagRecordOnWatchListHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesTheImporterNotificationWatchListHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<FlagRecordOnWatchListNotificationHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedWatchFlagCreator()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var creator = scope.Resolve<IWatchFlagCreator>();

                Assert.IsType<WatchFlagCreator>(creator);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesTheAssociateWatchFlagsFromPrimaryItahcHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<AssociateWatchFlagsFromPrimaryItahcHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesTheAssociateWatchFlagsFromNotificationHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<AssociateWatchFlagsFromNotificationHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedWatchFlagAssociator()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var associator = scope.Resolve<IWatchFlagAssociator>();

                Assert.IsType<WatchFlagAssociator>(associator);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesTheDetermineInspectionRequirementHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);
                scope.Register<ITracingService>(runtime.Tracing);

                var handler = scope.Resolve<DetermineInspectionRequirementHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedInspectionRequirementDeterminer()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);
                scope.Register<ITracingService>(runtime.Tracing);

                var determiner = scope.Resolve<IInspectionRequirementDeterminer>();

                Assert.IsType<InspectionRequirementDeterminer>(determiner);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedConfigurationParameterQueries()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);
                scope.Register<ITracingService>(runtime.Tracing);

                var queries = scope.Resolve<ConfigurationParameterQueries>();

                Assert.NotNull(queries);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithTracingService_ResolvesATimestampedLogWriter()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<ITracingService>(runtime.Tracing);

                var logWriter = scope.Resolve<ILogWriter>();
                logWriter.Log(Severity.Info, "Tag", "Message");

                Assert.IsType<TimestampedTracingLogWriter>(logWriter);
                Assert.Matches(@"^\d{4}-\d{2}-\d{2}T.*: Tag: Info: Message$", Assert.Single(runtime.Tracing.Messages));
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithServiceProvider_ResolvesTheImportsContextFactory()
        {
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IExecutionServiceProvider>(Mock.Of<IExecutionServiceProvider>());

                var factory = scope.Resolve<IImportsContextFactory>();

                Assert.IsType<ImportsContextFactory>(factory);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateReplacesAndReplacedByHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<PopulateReplacesAndReplacedByHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheReplacementLinker()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var linker = scope.Resolve<IReplacementLinker>();

                Assert.IsType<ReplacementLinker>(linker);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateIntegrationFormattedValuesHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);
                scope.Register<ITracingService>(runtime.Tracing);

                var handler = scope.Resolve<PopulateIntegrationFormattedValuesHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScope_ResolvesTheCommodityIdTypesFormatter()
        {
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                var formatter = scope.Resolve<ICommodityIdTypesFormatter>();

                Assert.IsType<CommodityIdTypesFormatter>(formatter);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateImpTypeHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<PopulateImpTypeHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateIdentificationFormatJsonHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);
                scope.Register<ITracingService>(runtime.Tracing);

                var handler = scope.Resolve<PopulateIdentificationFormatJsonHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScope_ResolvesTheIdentificationFormatter()
        {
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                var formatter = scope.Resolve<IIdentificationFormatter>();

                Assert.IsType<IdentificationFormatter>(formatter);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateCountriesOfTransitHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<PopulateCountriesOfTransitHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheCountriesOfTransitReplacer()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var replacer = scope.Resolve<ICountriesOfTransitReplacer>();

                Assert.IsType<CountriesOfTransitReplacer>(replacer);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheImpTypeResolver()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var resolver = scope.Resolve<IImpTypeResolver>();

                Assert.IsType<ImpTypeResolver>(resolver);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesCloneProcessesImportQueryHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<CloneProcessesImportQueryHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheImportQueryNoteCloner()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var cloner = scope.Resolve<IImportQueryNoteCloner>();

                Assert.IsType<ImportQueryNoteCloner>(cloner);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesImporterNotificationCountManagerHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<ImporterNotificationCountManagerHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPrimaryITAHCCountManagerHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<PrimaryITAHCCountManagerHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesInspectionsSinceLastCheckCounterManagerHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<InspectionsSinceLastCheckCounterManagerHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesTheItahcPopulateDevolvedOfficeHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<ItahcPopulateDevolvedOfficeHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesTheImporterNotificationPopulateDevolvedOfficeHandler()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IPluginExecution>(runtime.CreateExecution());
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var handler = scope.Resolve<NotificationPopulateDevolvedOfficeHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheDevolvedOfficeResolver()
        {
            var runtime = new PluginRuntime();
            using (var scope = PluginCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(runtime.Service.Object);

                var resolver = scope.Resolve<IDevolvedOfficeResolver>();

                Assert.IsType<DevolvedOfficeResolver>(resolver);
            }
        }
    }
}
