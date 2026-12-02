namespace Defra.Imports.UnitTests.Plugins.Itahc
{
    using System;
    using Defra.Imports.Application.CommodityIdTypes;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.Itahc;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The business rules are covered through the plug-in. These cover the step-contract check and how the values are
    // adapted and passed on.
    public sealed class PopulateIntegrationFormattedValuesHandlerTests
    {
        private const string PreImageName = "PreImage";
        private const string Formatted = "SpeciesName: Bos taurus; ";
        private const string ErrorText = "Error extracting and formatting id types. View the tracing service for more details";
        private const string UnsupportedMessage = "Delete";
        private const string OtherEntity = "defraimp_docom";

        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly Mock<ICommodityIdTypesFormatter> formatter = new Mock<ICommodityIdTypesFormatter>(MockBehavior.Strict);
        private readonly Mock<ILogWriter> logger = new Mock<ILogWriter>(MockBehavior.Strict);
        private readonly PopulateIntegrationFormattedValuesHandler handler;

        public PopulateIntegrationFormattedValuesHandlerTests()
        {
            this.handler = new PopulateIntegrationFormattedValuesHandler(this.formatter.Object, this.runtime.CreateExecution(), this.logger.Object);
        }

        [Fact]
        public void Constructor_NullFormatter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateIntegrationFormattedValuesHandler(null, this.runtime.CreateExecution(), this.logger.Object));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateIntegrationFormattedValuesHandler(this.formatter.Object, null, this.logger.Object));
        }

        [Fact]
        public void Constructor_NullLogger_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateIntegrationFormattedValuesHandler(this.formatter.Object, this.runtime.CreateExecution(), null));
        }

        [Theory]
        [InlineData("Create")]
        [InlineData("create")]
        public void Execute_Create_FormatsTheTargetWithNoPreImageAndSetsTheResultOnIt(string message)
        {
            var target = new defraimp_itahc { defraimp_CommodityComplementsText = "complements", defraimp_IdentificationOfAnimalsText = "animals", defraimp_SpeciesNomination = "Bos taurus" };
            this.ForPreOperation(message).WithTarget(target);
            this.formatter
                .Setup(value => value.Format(It.Is<CommodityIdTypesContext>(context => context.CommodityComplementsText == "complements" && context.IdentificationOfAnimalsText == "animals" && context.SpeciesNomination == "Bos taurus"), null))
                .Returns(Formatted);

            this.handler.Execute();

            Assert.Equal(Formatted, target.defraimp_CommodityIdTypes);
            this.formatter.VerifyAll();
        }

        [Theory]
        [InlineData("Update")]
        [InlineData("UPDATE")]
        public void Execute_Update_FormatsTheTargetWithThePreImageAndSetsTheResultOnIt(string message)
        {
            var target = new defraimp_itahc { defraimp_IdentificationOfAnimalsText = "animals" };
            var preImage = new defraimp_itahc { defraimp_CommodityComplementsText = "image complements", defraimp_SpeciesNomination = "From image" };
            this.ForPreOperation(message).WithTarget(target).WithPreImage(PreImageName, preImage);
            this.formatter
                .Setup(value => value.Format(
                    It.Is<CommodityIdTypesContext>(context => context.IdentificationOfAnimalsText == "animals" && context.CommodityComplementsText == null),
                    It.Is<CommodityIdTypesContext>(context => context.CommodityComplementsText == "image complements" && context.SpeciesNomination == "From image" && context.IdentificationOfAnimalsText == null)))
                .Returns(Formatted);

            this.handler.Execute();

            Assert.Equal(Formatted, target.defraimp_CommodityIdTypes);
            this.formatter.VerifyAll();
        }

        [Fact]
        public void Execute_WithALateBoundTarget_SetsTheResultOnTheTarget()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, Guid.NewGuid());
            target[defraimp_itahc.Fields.defraimp_IdentificationOfAnimalsText] = "animals";
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<CommodityIdTypesContext>(), null)).Returns(Formatted);

            this.handler.Execute();

            Assert.Equal(Formatted, target[defraimp_itahc.Fields.defraimp_CommodityIdTypes]);
        }

        [Fact]
        public void Execute_WhenThereIsNothingToFormat_LeavesTheTargetAlone()
        {
            var target = new defraimp_itahc { defraimp_CommodityIdTypes = "Existing" };
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<CommodityIdTypesContext>(), null)).Returns((string)null);

            this.handler.Execute();

            Assert.Equal("Existing", target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WhenTheResultIsEmpty_SetsTheEmptyString()
        {
            var target = new defraimp_itahc();
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<CommodityIdTypesContext>(), null)).Returns(string.Empty);

            this.handler.Execute();

            Assert.True(target.Contains(defraimp_itahc.Fields.defraimp_CommodityIdTypes));
            Assert.Equal(string.Empty, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WhenFormattingFails_SetsTheErrorTextAndTracesTheFailureWithoutRethrowing()
        {
            var target = new defraimp_itahc { defraimp_CommodityIdTypes = "Existing" };
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<CommodityIdTypesContext>(), null)).Throws(new InvalidOperationException("Bad JSON."));
            this.logger.Setup(value => value.Log(Severity.Error, "PopulateIntegrationFormattedValues", It.Is<string>(message => message.StartsWith("Bad JSON." + Environment.NewLine, StringComparison.Ordinal))));

            this.handler.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIdTypes);
            this.logger.VerifyAll();
        }

        [Fact]
        public void Execute_WhenTheTargetIsMissing_ThrowsWithoutFormatting()
        {
            this.ForPreOperation("Create").WithoutTarget();

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_WhenTheTargetIsNotAnEntity_ThrowsWithoutFormatting()
        {
            this.ForPreOperation("Create");
            this.runtime.InputParameters[PluginInputParameters.Target] = new EntityReference(defraimp_itahc.EntityLogicalName, Guid.NewGuid());

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_WhenTheTargetIsAnotherEntity_ThrowsWithoutFormatting()
        {
            this.ForPreOperation("Create").WithTarget(new Entity(OtherEntity, Guid.NewGuid()));

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_UnsupportedMessage_ThrowsWithoutFormatting()
        {
            this.ForPreOperation(UnsupportedMessage).WithTarget(new defraimp_itahc());

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_OtherEntity_ThrowsWithoutFormatting()
        {
            this.runtime.ForStep("Create", OtherEntity, PluginStages.PreOperation, PluginModes.Synchronous).WithTarget(new defraimp_itahc());

            this.AssertFailsWithoutFormatting();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PostOperation)]
        public void Execute_StageOtherThanPreOperation_ThrowsWithoutFormatting(int stage)
        {
            this.runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(new defraimp_itahc());

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_AsynchronousMode_ThrowsWithoutFormatting()
        {
            this.runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, PluginStages.PreOperation, PluginModes.Asynchronous).WithTarget(new defraimp_itahc());

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_UpdateWithoutThePreImage_ThrowsWithoutFormatting()
        {
            this.ForPreOperation("Update").WithTarget(new defraimp_itahc());

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_UpdateWithAPreImageOfAnotherName_ThrowsWithoutFormatting()
        {
            this.ForPreOperation("Update").WithTarget(new defraimp_itahc()).WithPreImage("Other", new defraimp_itahc());

            this.AssertFailsWithoutFormatting();
        }

        private PluginRuntime ForPreOperation(string message)
        {
            return this.runtime.ForStep(message, defraimp_itahc.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous);
        }

        private void AssertFailsWithoutFormatting()
        {
            Assert.Throws<InvalidOperationException>(() => this.handler.Execute());
            this.formatter.VerifyNoOtherCalls();
            this.logger.VerifyNoOtherCalls();
        }
    }
}
