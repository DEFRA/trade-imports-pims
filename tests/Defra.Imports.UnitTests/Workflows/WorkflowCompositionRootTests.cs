namespace Defra.Imports.UnitTests.Workflows
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Dataverse.Contexts;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.Infrastructure.Execution;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows;
    using Defra.Imports.Workflows.Autonumber;
    using Defra.Imports.Workflows.ImportApplication;
    using Defra.Imports.Workflows.ImporterNotification;
    using Defra.Imports.Workflows.MatchRecord;
    using Defra.Imports.Workflows.Utils;
    using Defra.Imports.Xrm.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    public sealed class WorkflowCompositionRootTests
    {
        [Fact]
        public void Root_AccessedRepeatedly_ReturnsTheSameInstance()
        {
            Assert.Same(WorkflowCompositionRoot.Root, WorkflowCompositionRoot.Root);
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesDetermineInspectionRequirementHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<DetermineInspectionRequirement>(new DetermineInspectionRequirement());

                var handler = scope.Resolve<DetermineInspectionRequirementHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesInspectionPlaceOfOriginChangeHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<InspectionPlaceOfOriginChange>(new InspectionPlaceOfOriginChange());

                var handler = scope.Resolve<InspectionPlaceOfOriginChangeHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesAssociateImportRecordToMatchRecordHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<AssociateImportRecordToMatchRecord>(new AssociateImportRecordToMatchRecord());

                var handler = scope.Resolve<AssociateImportRecordToMatchRecordHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesIncrementAutonumberHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<IncrementAutonumber>(new IncrementAutonumber());

                var handler = scope.Resolve<IncrementAutonumberHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesDecrementAutonumberHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<DecrementAutonumber>(new DecrementAutonumber());

                var handler = scope.Resolve<DecrementAutonumberHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesResetAutonumberHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<ResetAutonumber>(new ResetAutonumber());

                var handler = scope.Resolve<ResetAutonumberHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedInspectionRequirementDeterminer()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                var determiner = scope.Resolve<IInspectionRequirementDeterminer>();

                Assert.IsType<InspectionRequirementDeterminer>(determiner);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedInspectionPlaceOfOriginChanger()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                var changer = scope.Resolve<IInspectionPlaceOfOriginChanger>();

                Assert.IsType<InspectionPlaceOfOriginChanger>(changer);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithOrganizationService_ResolvesTheSharedConfigurationParameterQueries()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                var queries = scope.Resolve<ConfigurationParameterQueries>();

                Assert.NotNull(queries);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithTracingService_ResolvesAnUntimestampedLogWriter()
        {
            var tracing = new RecordingTracingService();
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<ITracingService>(tracing);

                var logWriter = scope.Resolve<ILogWriter>();
                logWriter.Log(Severity.Info, "Tag", "Message");

                Assert.IsType<UntimestampedTracingLogWriter>(logWriter);
                Assert.Equal("Tag: Info: Message", Assert.Single(tracing.Messages));
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithServiceProvider_ResolvesTheImportsContextFactory()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IExecutionServiceProvider>(Mock.Of<IExecutionServiceProvider>());

                var factory = scope.Resolve<IImportsContextFactory>();

                Assert.IsType<ImportsContextFactory>(factory);
            }
        }

        [Fact]
        public void Root_ExecutionScope_DoesNotProvidePluginExecutionContext()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                Assert.Throws<InvalidOperationException>(() => scope.Resolve<IPluginExecutionContext>());
            }
        }

        [Fact]
        public void Root_ExecutionScope_DoesNotProvideTheActivityItself()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                Assert.Throws<InvalidOperationException>(() => scope.Resolve<DetermineInspectionRequirement>());
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesDecrementPlaceOfOriginCountersHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<DecrementPlaceOfOriginCounters>(new DecrementPlaceOfOriginCounters());

                var handler = scope.Resolve<DecrementPlaceOfOriginCountersHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesRandomRiskAssessmentHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<RandomRiskAssessment>(new RandomRiskAssessment());

                var handler = scope.Resolve<RandomRiskAssessmentHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesAutomatedRiskLevelAssignmentHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<AutomatedRiskLevelAssignment>(new AutomatedRiskLevelAssignment());

                var handler = scope.Resolve<AutomatedRiskLevelAssignmentHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesMapFieldsFromItahcToImportRecordHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<MapFieldsFromItahcToImportRecord>(new MapFieldsFromItahcToImportRecord());

                var handler = scope.Resolve<MapFieldsFromItahcToImportRecordHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesMapFieldsFromNotificationToImportRecordHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<MapFieldsFromNotificationToImportRecord>(new MapFieldsFromNotificationToImportRecord());

                var handler = scope.Resolve<MapFieldsFromNotificationToImportRecordHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateImportRecordFromITAHCHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<PopulateImportRecordFromITAHC>(new PopulateImportRecordFromITAHC());

                var handler = scope.Resolve<PopulateImportRecordFromITAHCHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateImportRecordFromImporterNotificationHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<PopulateImportRecordFromImporterNotification>(new PopulateImportRecordFromImporterNotification());

                var handler = scope.Resolve<PopulateImportRecordFromImporterNotificationHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesCountRecordsByFetchXmlHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());
                scope.Register<IWorkflowContext>(Mock.Of<IWorkflowContext>());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<CountRecordsByFetchXml>(new CountRecordsByFetchXml());

                var handler = scope.Resolve<CountRecordsByFetchXmlHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPotentialRelatedImportRecordSearchHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());
                scope.Register<IWorkflowContext>(Mock.Of<IWorkflowContext>());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<PotentialRelatedImportRecordSearch>(new PotentialRelatedImportRecordSearch());

                var handler = scope.Resolve<PotentialRelatedImportRecordSearchHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesUpsertImporterNotificationHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<UpsertImporterNotification>(new UpsertImporterNotification());

                var handler = scope.Resolve<UpsertImporterNotificationHandler>();

                Assert.NotNull(handler);
            }
        }

        [Fact]
        public void Root_ExecutionScopeWithRuntimeServices_ResolvesPopulateCountriesOfTransitFromNotificationHandler()
        {
            using (var scope = WorkflowCompositionRoot.Root.CreateExecutionScope())
            {
                scope.Register<IOrganizationService>(Mock.Of<IOrganizationService>());
                scope.Register<ITracingService>(new RecordingTracingService());

                // The host supplies a CodeActivityContext that cannot be constructed outside the workflow runtime;
                // resolution only stores it, so an uninitialised instance is enough to prove the graph resolves.
                scope.Register<CodeActivityContext>((CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext)));
                scope.Register<PopulateCountriesOfTransitFromNotification>(new PopulateCountriesOfTransitFromNotification());

                var handler = scope.Resolve<PopulateCountriesOfTransitFromNotificationHandler>();

                Assert.NotNull(handler);
            }
        }
    }
}
