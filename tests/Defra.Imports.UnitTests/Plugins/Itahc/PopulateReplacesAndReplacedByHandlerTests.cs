namespace Defra.Imports.UnitTests.Plugins.Itahc
{
    using System;
    using Defra.Imports.Application.Replacements;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.Itahc;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class PopulateReplacesAndReplacedByHandlerTests
    {
        private const string Replaced = "OLD-1";
        private const string Replacing = "NEW-1";

        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly Mock<IReplacementLinker> linker = new Mock<IReplacementLinker>(MockBehavior.Strict);
        private readonly Guid recordId = Guid.NewGuid();
        private readonly PopulateReplacesAndReplacedByHandler handler;

        public PopulateReplacesAndReplacedByHandlerTests()
        {
            this.handler = new PopulateReplacesAndReplacedByHandler(this.linker.Object, this.runtime.CreateExecution());
        }

        [Fact]
        public void Constructor_NullLinker_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateReplacesAndReplacedByHandler(null, this.runtime.CreateExecution()));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateReplacesAndReplacedByHandler(this.linker.Object, null));
        }

        [Theory]
        [InlineData("Create", defraimp_itahc.EntityLogicalName)]
        [InlineData("Update", defraimp_itahc.EntityLogicalName)]
        [InlineData("create", defraimp_docom.EntityLogicalName)]
        [InlineData("Update", defraimp_docom.EntityLogicalName)]
        public void Execute_OnTheRegisteredSteps_LinksTheReplacedReferenceAndSetsTheLookupOnTheTarget(string message, string entityName)
        {
            var found = new EntityReference(null, Guid.NewGuid());
            var target = new Entity(entityName, this.recordId);
            target[defraimp_itahc.Fields.defraimp_ReplacedReferenceNumber] = Replaced;
            this.ForPostOperation(message, entityName).WithTarget(target);
            this.linker
                .Setup(value => value.LinkReplaced(It.Is<EntityReference>(record => record.Id == this.recordId && record.LogicalName == entityName), Replaced))
                .Returns(found);

            this.handler.Execute();

            Assert.Same(found, target[defraimp_itahc.Fields.defraimp_ReplacedById]);
            Assert.False(target.Contains(defraimp_itahc.Fields.defraimp_ReplacesId));
            this.linker.VerifyAll();
        }

        [Fact]
        public void Execute_WithTheReplacingReference_LinksItAndSetsTheLookupOnTheTarget()
        {
            var found = new EntityReference(null, Guid.NewGuid());
            var target = new Entity(defraimp_docom.EntityLogicalName, this.recordId);
            target[defraimp_itahc.Fields.defraimp_ReplacingReferenceNumber] = Replacing;
            this.ForPostOperation("Create", defraimp_docom.EntityLogicalName).WithTarget(target);
            this.linker.Setup(value => value.LinkReplacing(It.Is<EntityReference>(record => record.Id == this.recordId), Replacing)).Returns(found);

            this.handler.Execute();

            Assert.Same(found, target[defraimp_itahc.Fields.defraimp_ReplacesId]);
            Assert.False(target.Contains(defraimp_itahc.Fields.defraimp_ReplacedById));
            this.linker.VerifyAll();
        }

        [Fact]
        public void Execute_WithBothReferences_LinksTheReplacedOneFirst()
        {
            var order = new System.Collections.Generic.List<string>();
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.recordId);
            target[defraimp_itahc.Fields.defraimp_ReplacedReferenceNumber] = Replaced;
            target[defraimp_itahc.Fields.defraimp_ReplacingReferenceNumber] = Replacing;
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.linker.Setup(value => value.LinkReplaced(It.IsAny<EntityReference>(), Replaced)).Callback(() => order.Add("replaced")).Returns((EntityReference)null);
            this.linker.Setup(value => value.LinkReplacing(It.IsAny<EntityReference>(), Replacing)).Callback(() => order.Add("replacing")).Returns((EntityReference)null);

            this.handler.Execute();

            Assert.Equal(new[] { "replaced", "replacing" }, order);
        }

        [Fact]
        public void Execute_WhenNothingIsFound_LeavesTheTargetUnchanged()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.recordId);
            target[defraimp_itahc.Fields.defraimp_ReplacedReferenceNumber] = Replaced;
            this.ForPostOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.linker.Setup(value => value.LinkReplaced(It.IsAny<EntityReference>(), Replaced)).Returns((EntityReference)null);

            this.handler.Execute();

            Assert.False(target.Contains(defraimp_itahc.Fields.defraimp_ReplacedById));
        }

        [Fact]
        public void Execute_WithNoReferenceNumbers_DoesNotCallTheLinker()
        {
            this.ForPostOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(new Entity(defraimp_itahc.EntityLogicalName, this.recordId));

            this.handler.Execute();

            this.linker.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WhenTheLinkerFails_DoesNotCatchTheFailure()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.recordId);
            target[defraimp_itahc.Fields.defraimp_ReplacedReferenceNumber] = Replaced;
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.linker.Setup(value => value.LinkReplaced(It.IsAny<EntityReference>(), Replaced)).Throws(new InvalidOperationException("The read failed."));

            var exception = Assert.Throws<InvalidOperationException>(() => this.handler.Execute());

            Assert.Equal("The read failed.", exception.Message);
        }

        [Fact]
        public void Execute_WhenTheTargetIsMissing_Throws()
        {
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithoutTarget();

            this.AssertFailsWithoutLinking();
        }

        [Fact]
        public void Execute_WhenTheTargetIsNotAnEntity_Throws()
        {
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName);
            this.runtime.InputParameters[PluginInputParameters.Target] = new EntityReference(defraimp_itahc.EntityLogicalName, this.recordId);

            this.AssertFailsWithoutLinking();
        }

        [Fact]
        public void Execute_UnsupportedMessage_Throws()
        {
            this.ForPostOperation("Delete", defraimp_itahc.EntityLogicalName).WithTarget(this.TargetWithReplaced(defraimp_itahc.EntityLogicalName));

            this.AssertFailsWithoutLinking();
        }

        [Fact]
        public void Execute_OtherContextEntity_Throws()
        {
            this.ForPostOperation("Create", "account").WithTarget(this.TargetWithReplaced(defraimp_itahc.EntityLogicalName));

            this.AssertFailsWithoutLinking();
        }

        [Fact]
        public void Execute_OtherTargetEntity_Throws()
        {
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.TargetWithReplaced("account"));

            this.AssertFailsWithoutLinking();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PreOperation)]
        public void Execute_StageOtherThanPostOperation_Throws(int stage)
        {
            this.runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(this.TargetWithReplaced(defraimp_itahc.EntityLogicalName));

            this.AssertFailsWithoutLinking();
        }

        [Fact]
        public void Execute_AsynchronousMode_Throws()
        {
            this.runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, PluginStages.PostOperation, PluginModes.Asynchronous).WithTarget(this.TargetWithReplaced(defraimp_itahc.EntityLogicalName));

            this.AssertFailsWithoutLinking();
        }

        private PluginRuntime ForPostOperation(string message, string entityName)
        {
            return this.runtime.ForStep(message, entityName, PluginStages.PostOperation, PluginModes.Synchronous);
        }

        private Entity TargetWithReplaced(string entityName)
        {
            var target = new Entity(entityName, this.recordId);
            target[defraimp_itahc.Fields.defraimp_ReplacedReferenceNumber] = Replaced;
            return target;
        }

        private void AssertFailsWithoutLinking()
        {
            Assert.Throws<InvalidOperationException>(() => this.handler.Execute());
            this.linker.VerifyNoOtherCalls();
        }
    }
}
