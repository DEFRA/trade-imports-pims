namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Application.ImpTypes;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class PopulateImpTypeHandlerTests
    {
        private const string Code = "CVEDA";
        private const string UnsupportedMessage = "Delete";
        private const string OtherEntity = "account";

        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly Mock<IImpTypeResolver> resolver = new Mock<IImpTypeResolver>(MockBehavior.Strict);
        private readonly PopulateImpTypeHandler handler;

        public PopulateImpTypeHandlerTests()
        {
            this.handler = new PopulateImpTypeHandler(this.resolver.Object, this.runtime.CreateExecution());
        }

        [Fact]
        public void Constructor_NullResolver_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateImpTypeHandler(null, this.runtime.CreateExecution()));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateImpTypeHandler(this.resolver.Object, null));
        }

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        [InlineData("create")]
        public void Execute_OnTheRegisteredMessages_ResolvesTheTargetsCodeAndSetsTheLookup(string message)
        {
            var impType = new EntityReference(defraimp_imptype.EntityLogicalName, Guid.NewGuid());
            var target = new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_ImpType = Code };
            this.ForPreOperation(message).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Code)).Returns(impType);

            this.handler.Execute();

            Assert.Same(impType, target.defraimp_imptypeid);
            this.resolver.Verify(value => value.Resolve(Code), Times.Once);
        }

        [Fact]
        public void Execute_WhenNoImpTypeIsResolved_LeavesTheTargetUnchanged()
        {
            var target = new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_ImpType = Code };
            this.ForPreOperation("Create").WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Code)).Returns((EntityReference)null);

            this.handler.Execute();

            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_imptypeid));
        }

        [Fact]
        public void Execute_WhenTheTargetHasNoCode_PassesNullToTheResolver()
        {
            this.ForPreOperation("Update").WithTarget(new defraimp_ImporterNotification { Id = Guid.NewGuid() });
            this.resolver.Setup(value => value.Resolve(null)).Returns((EntityReference)null);

            this.handler.Execute();

            this.resolver.Verify(value => value.Resolve(null), Times.Once);
        }

        [Fact]
        public void Execute_Create_DoesNotCatchTheResolversFailure()
        {
            this.ForPreOperation("Create").WithTarget(new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_ImpType = Code });
            this.resolver.Setup(value => value.Resolve(Code)).Throws(new InvalidOperationException("The read failed."));

            var exception = Assert.Throws<InvalidOperationException>(() => this.handler.Execute());

            Assert.Equal("The read failed.", exception.Message);
        }

        [Fact]
        public void Execute_WhenTheTargetIsMissing_Throws()
        {
            this.ForPreOperation("Create").WithoutTarget();

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_WhenTheTargetIsNotAnEntity_Throws()
        {
            this.ForPreOperation("Create");
            this.runtime.InputParameters[PluginInputParameters.Target] = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_UnsupportedMessage_Throws()
        {
            this.ForPreOperation(UnsupportedMessage).WithTarget(new defraimp_ImporterNotification { defraimp_ImpType = Code });

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_OtherEntity_Throws()
        {
            this.runtime.ForStep("Create", OtherEntity, PluginStages.PreOperation, PluginModes.Synchronous).WithTarget(new defraimp_ImporterNotification { defraimp_ImpType = Code });

            this.AssertFailsWithoutResolving();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PostOperation)]
        public void Execute_StageOtherThanPreOperation_Throws(int stage)
        {
            this.runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(new defraimp_ImporterNotification { defraimp_ImpType = Code });

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_AsynchronousMode_Throws()
        {
            this.runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Asynchronous).WithTarget(new defraimp_ImporterNotification { defraimp_ImpType = Code });

            this.AssertFailsWithoutResolving();
        }

        private PluginRuntime ForPreOperation(string message)
        {
            return this.runtime.ForStep(message, defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous);
        }

        private void AssertFailsWithoutResolving()
        {
            Assert.Throws<InvalidOperationException>(() => this.handler.Execute());
            this.resolver.Verify(value => value.Resolve(It.IsAny<string>()), Times.Never);
        }
    }
}
