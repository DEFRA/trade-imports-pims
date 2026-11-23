namespace Defra.Imports.UnitTests.Plugins.Itahc
{
    using System;
    using System.Linq;
    using Defra.Imports.Application.DevolvedOffices;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.Itahc;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class PopulateDevolvedOfficeHandlerTests
    {
        private const string Postcode = "SY22 5AA";
        private const string PostcodeField = "defraimp_placeofdestinationaddresspostcode";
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
        [InlineData("Create", defraimp_itahc.EntityLogicalName)]
        [InlineData("Update", defraimp_itahc.EntityLogicalName)]
        [InlineData("create", defraimp_itahc.EntityLogicalName)]
        [InlineData("Create", defraimp_docom.EntityLogicalName)]
        [InlineData("Update", defraimp_docom.EntityLogicalName)]
        public void Execute_OnTheRegisteredSteps_ResolvesTheTargetsPostcodeAndSetsTheDevolvedOffice(string message, string entityName)
        {
            var office = new EntityReference("team", Guid.NewGuid());
            var target = Target(entityName, Postcode);
            this.ForPreOperation(message, entityName).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Postcode)).Returns(office);

            this.handler.Execute();

            Assert.Same(office, target[DevolvedOfficeField]);
            this.resolver.Verify(value => value.Resolve(Postcode), Times.Once);
        }

        // Moved from the ITAHC entry point tests, where the resolver is not replaced: these concern the Target only.
        [Fact]
        public void Execute_WithAResolvedOffice_ChangesOnlyTheDevolvedOfficeOfTheTarget()
        {
            var target = Target(defraimp_itahc.EntityLogicalName, Postcode);
            target["defraimp_name"] = "ITAHC";
            var before = new System.Collections.Generic.List<string>(target.Attributes.Keys);
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Postcode)).Returns(new EntityReference("team", Guid.NewGuid()));

            this.handler.Execute();

            before.Add(DevolvedOfficeField);
            Assert.Equal(before.OrderBy(key => key, StringComparer.Ordinal), target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.Equal(Postcode, target[PostcodeField]);
            Assert.Equal("ITAHC", target["defraimp_name"]);
        }

        [Fact]
        public void Execute_WithAnExistingDevolvedOffice_ReplacesItWithTheResolvedOffice()
        {
            var office = new EntityReference("team", Guid.NewGuid());
            var target = Target(defraimp_itahc.EntityLogicalName, Postcode);
            target[DevolvedOfficeField] = new EntityReference("team", Guid.NewGuid());
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Postcode)).Returns(office);

            this.handler.Execute();

            Assert.Same(office, target[DevolvedOfficeField]);
        }

        [Fact]
        public void Execute_WhenTheTargetHasNoPostcode_PassesNullToTheResolver()
        {
            var office = new EntityReference("team", Guid.NewGuid());
            var target = new Entity(defraimp_itahc.EntityLogicalName, Guid.NewGuid());
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(null)).Returns(office);

            this.handler.Execute();

            Assert.Same(office, target[DevolvedOfficeField]);
        }

        [Fact]
        public void Execute_WhenThePostcodeIsNotAString_PassesNullToTheResolver()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, Guid.NewGuid());
            target[PostcodeField] = 42;
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(null)).Returns(new EntityReference("team", Guid.NewGuid()));

            this.handler.Execute();

            this.resolver.Verify(value => value.Resolve(null), Times.Once);
        }

        [Fact]
        public void Execute_WhenTheResolverReturnsNull_SetsTheAttributeToNull()
        {
            var target = Target(defraimp_itahc.EntityLogicalName, Postcode);
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.resolver.Setup(value => value.Resolve(Postcode)).Returns((EntityReference)null);

            this.handler.Execute();

            Assert.True(target.Contains(DevolvedOfficeField));
            Assert.Null(target[DevolvedOfficeField]);
        }

        [Fact]
        public void Execute_DoesNotCatchTheResolversFailure()
        {
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(Target(defraimp_itahc.EntityLogicalName, Postcode));
            this.resolver.Setup(value => value.Resolve(Postcode)).Throws(new InvalidOperationException("The read failed."));

            var exception = Assert.Throws<InvalidOperationException>(() => this.handler.Execute());

            Assert.Equal("The read failed.", exception.Message);
        }

        [Fact]
        public void Execute_WhenTheTargetIsMissing_Throws()
        {
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithoutTarget();

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_WhenTheTargetIsNotAnEntity_Throws()
        {
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName);
            this.runtime.InputParameters[PluginInputParameters.Target] = new EntityReference(defraimp_itahc.EntityLogicalName, Guid.NewGuid());

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_UnsupportedMessage_Throws()
        {
            this.ForPreOperation(UnsupportedMessage, defraimp_itahc.EntityLogicalName).WithTarget(Target(defraimp_itahc.EntityLogicalName, Postcode));

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_OtherEntityInTheContext_Throws()
        {
            this.ForPreOperation("Create", OtherEntity).WithTarget(Target(defraimp_itahc.EntityLogicalName, Postcode));

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_OtherEntityAsTheTarget_Throws()
        {
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(new Entity(OtherEntity, Guid.NewGuid()));

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_ImporterNotification_Throws()
        {
            this.ForPreOperation("Create", defraimp_ImporterNotification.EntityLogicalName).WithTarget(new Entity(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid()));

            this.AssertFailsWithoutResolving();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PostOperation)]
        public void Execute_StageOtherThanPreOperation_Throws(int stage)
        {
            this.runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(Target(defraimp_itahc.EntityLogicalName, Postcode));

            this.AssertFailsWithoutResolving();
        }

        [Fact]
        public void Execute_AsynchronousMode_Throws()
        {
            this.runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, PluginStages.PreOperation, PluginModes.Asynchronous).WithTarget(Target(defraimp_itahc.EntityLogicalName, Postcode));

            this.AssertFailsWithoutResolving();
        }

        private static Entity Target(string entityName, string postcode)
        {
            var target = new Entity(entityName, Guid.NewGuid());
            target[PostcodeField] = postcode;
            return target;
        }

        private PluginRuntime ForPreOperation(string message, string entityName)
        {
            return this.runtime.ForStep(message, entityName, PluginStages.PreOperation, PluginModes.Synchronous);
        }

        private void AssertFailsWithoutResolving()
        {
            Assert.Throws<InvalidOperationException>(() => this.handler.Execute());
            this.resolver.Verify(value => value.Resolve(It.IsAny<string>()), Times.Never);
        }
    }
}
