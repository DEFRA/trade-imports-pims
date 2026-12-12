namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Application.DevolvedOffices;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class PopulateDevolvedOfficeHandlerTests
    {
        private const string Postcode = "SY22 5AA";
        private const string PostcodeField = "defraimp_placeofdestinationaddresspostalzipcode";
        private const string ItahcPostcodeField = "defraimp_placeofdestinationaddresspostcode";
        private const string DevolvedOfficeField = "defraimp_devolvedoffice";
        private const string UnsupportedMessage = "Delete";
        private const string OtherEntity = "account";

        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly Mock<IDevolvedOfficeResolver> resolver = new Mock<IDevolvedOfficeResolver>(MockBehavior.Strict);
        private readonly PopulateDevolvedOfficeHandler handler;

        public PopulateDevolvedOfficeHandlerTests()
        {
            this.handler = new PopulateDevolvedOfficeHandler(this.resolver.Object, this.runtime.CreateExecution());
        }

        [Fact]
        public void Constructor_NullResolver_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateDevolvedOfficeHandler(null, this.runtime.CreateExecution()));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateDevolvedOfficeHandler(this.resolver.Object, null));
        }

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        [InlineData("create")]
        public void Execute_OnTheRegisteredMessages_ResolvesTheTargetsPostcodeAndSetsTheDevolvedOffice(string message)
        {
            var office = new EntityReference("team", Guid.NewGuid());
            var target = Target(Postcode);
            this.ForPreOperation(message).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Postcode)).Returns(office);

            this.handler.Execute();

            Assert.Same(office, target[DevolvedOfficeField]);
            this.resolver.Verify(value => value.Resolve(Postcode), Times.Once);
        }

        [Fact]
        public void Execute_WhenTheTargetHasOnlyTheItahcPostcode_PassesNullToTheResolver()
        {
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());
            target[ItahcPostcodeField] = Postcode;
            this.ForPreOperation("Update").WithTarget(target);
            this.resolver.Setup(value => value.Resolve(null)).Returns(new EntityReference("team", Guid.NewGuid()));

            this.handler.Execute();

            this.resolver.Verify(value => value.Resolve(null), Times.Once);
        }

        [Fact]
        public void Execute_WhenTheResolverReturnsNull_SetsTheAttributeToNull()
        {
            var target = Target(Postcode);
            this.ForPreOperation("Create").WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Postcode)).Returns((EntityReference)null);

            this.handler.Execute();

            Assert.True(target.Contains(DevolvedOfficeField));
            Assert.Null(target[DevolvedOfficeField]);
        }

        [Fact]
        public void Execute_DoesNotCatchTheResolversFailure()
        {
            this.ForPreOperation("Create").WithTarget(Target(Postcode));
            this.resolver.Setup(value => value.Resolve(Postcode)).Throws(new InvalidOperationException("The read failed."));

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
            this.ForPreOperation(UnsupportedMessage).WithTarget(Target(Postcode));

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_OtherEntityInTheContext_Throws()
        {
            this.runtime.ForStep("Create", OtherEntity, PluginStages.PreOperation, PluginModes.Synchronous).WithTarget(Target(Postcode));

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_OtherEntityAsTheTarget_Throws()
        {
            this.ForPreOperation("Create").WithTarget(new Entity(OtherEntity, Guid.NewGuid()));

            this.AssertFailsWithoutResolving();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PostOperation)]
        public void Execute_StageOtherThanPreOperation_Throws(int stage)
        {
            this.runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(Target(Postcode));

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_AsynchronousMode_Throws()
        {
            this.runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Asynchronous).WithTarget(Target(Postcode));

            this.AssertFailsWithoutResolving();
        }

        private static Entity Target(string postcode)
        {
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());
            target[PostcodeField] = postcode;
            return target;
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
