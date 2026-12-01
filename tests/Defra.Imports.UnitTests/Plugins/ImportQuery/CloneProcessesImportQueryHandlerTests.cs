namespace Defra.Imports.UnitTests.Plugins.ImportQuery
{
    using System;
    using Defra.Imports.Application.ImportQueries;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImportQuery;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class CloneProcessesImportQueryHandlerTests
    {
        private const string OtherEntity = "account";

        private readonly Guid cloneId = Guid.NewGuid();
        private readonly Guid originalId = Guid.NewGuid();
        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly Mock<IImportQueryNoteCloner> cloner = new Mock<IImportQueryNoteCloner>(MockBehavior.Strict);
        private readonly CloneProcessesImportQueryHandler handler;

        public CloneProcessesImportQueryHandlerTests()
        {
            this.handler = new CloneProcessesImportQueryHandler(this.cloner.Object, this.runtime.CreateExecution());
        }

        [Fact]
        public void Constructor_NullNoteCloner_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CloneProcessesImportQueryHandler(null, this.runtime.CreateExecution()));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CloneProcessesImportQueryHandler(this.cloner.Object, null));
        }

        [Theory]
        [InlineData("Create")]
        [InlineData("create")]
        public void Execute_OnTheRegisteredMessage_PassesTheIdentifiersOfTheTargetAndItsOriginalQuery(string message)
        {
            this.ForPostOperation(message).WithTarget(new defraimp_importquery
            {
                Id = this.cloneId,
                defraimp_OriginalQuery = new EntityReference(defraimp_importquery.EntityLogicalName, this.originalId),
            });
            this.cloner.Setup(value => value.CloneNotes(It.IsAny<CloneImportQueryNotesContext>()));

            this.handler.Execute();

            this.cloner.Verify(
                value => value.CloneNotes(It.Is<CloneImportQueryNotesContext>(context => context.ImportQueryId == this.cloneId && context.OriginalQueryId == this.originalId)),
                Times.Once);
        }

        [Fact]
        public void Execute_WithALateBoundTarget_PassesTheIdentifiersOfTheTargetAndItsOriginalQuery()
        {
            var target = new Entity(defraimp_importquery.EntityLogicalName, this.cloneId);
            target[defraimp_importquery.Fields.defraimp_OriginalQuery] = new EntityReference(defraimp_importquery.EntityLogicalName, this.originalId);
            this.ForPostOperation("Create").WithTarget(target);
            this.cloner.Setup(value => value.CloneNotes(It.IsAny<CloneImportQueryNotesContext>()));

            this.handler.Execute();

            this.cloner.Verify(
                value => value.CloneNotes(It.Is<CloneImportQueryNotesContext>(context => context.ImportQueryId == this.cloneId && context.OriginalQueryId == this.originalId)),
                Times.Once);
        }

        [Fact]
        public void Execute_WithNoOriginalQuery_PassesNoOriginalQuery()
        {
            this.ForPostOperation("Create").WithTarget(new defraimp_importquery { Id = this.cloneId });
            this.cloner.Setup(value => value.CloneNotes(It.IsAny<CloneImportQueryNotesContext>()));

            this.handler.Execute();

            this.cloner.Verify(
                value => value.CloneNotes(It.Is<CloneImportQueryNotesContext>(context => context.ImportQueryId == this.cloneId && context.OriginalQueryId == null)),
                Times.Once);
        }

        [Fact]
        public void Execute_DoesNotCatchTheClonersFailure()
        {
            this.ForPostOperation("Create").WithTarget(new defraimp_importquery { Id = this.cloneId });
            this.cloner.Setup(value => value.CloneNotes(It.IsAny<CloneImportQueryNotesContext>())).Throws(new InvalidOperationException("The save failed."));

            var exception = Assert.Throws<InvalidOperationException>(() => this.handler.Execute());

            Assert.Equal("The save failed.", exception.Message);
        }

        [Fact]
        public void Execute_WhenTheTargetIsMissing_Throws()
        {
            this.ForPostOperation("Create").WithoutTarget();

            this.AssertFailsWithoutCloning();
        }

        [Fact]
        public void Execute_WhenTheTargetIsNotAnEntity_Throws()
        {
            this.ForPostOperation("Create");
            this.runtime.InputParameters[PluginInputParameters.Target] = new EntityReference(defraimp_importquery.EntityLogicalName, this.cloneId);

            this.AssertFailsWithoutCloning();
        }

        [Theory]
        [InlineData("Update")]
        [InlineData("Delete")]
        public void Execute_UnsupportedMessage_Throws(string message)
        {
            this.ForPostOperation(message).WithTarget(new defraimp_importquery { Id = this.cloneId });

            this.AssertFailsWithoutCloning();
        }

        [Fact]
        public void Execute_OtherEntity_Throws()
        {
            this.runtime.ForStep("Create", OtherEntity, PluginStages.PostOperation, PluginModes.Synchronous).WithTarget(new defraimp_importquery { Id = this.cloneId });

            this.AssertFailsWithoutCloning();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PreOperation)]
        public void Execute_StageOtherThanPostOperation_Throws(int stage)
        {
            this.runtime.ForStep("Create", defraimp_importquery.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(new defraimp_importquery { Id = this.cloneId });

            this.AssertFailsWithoutCloning();
        }

        [Fact]
        public void Execute_AsynchronousMode_Throws()
        {
            this.runtime.ForStep("Create", defraimp_importquery.EntityLogicalName, PluginStages.PostOperation, PluginModes.Asynchronous).WithTarget(new defraimp_importquery { Id = this.cloneId });

            this.AssertFailsWithoutCloning();
        }

        private PluginRuntime ForPostOperation(string message)
        {
            return this.runtime.ForStep(message, defraimp_importquery.EntityLogicalName, PluginStages.PostOperation, PluginModes.Synchronous);
        }

        private void AssertFailsWithoutCloning()
        {
            Assert.Throws<InvalidOperationException>(() => this.handler.Execute());
            this.cloner.Verify(value => value.CloneNotes(It.IsAny<CloneImportQueryNotesContext>()), Times.Never);
        }
    }
}
