namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Application.IdentificationFormatting;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class PopulateIdentificationFormatJsonHandlerTests
    {
        private const string FailureText = "Error extracting and formatting id types. View the tracing service for more details";
        private const string CommodityJson = "[{'complementID':1}]";
        private const string IdentificationJson = "[{'complementID':2}]";

        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly Mock<IIdentificationFormatter> formatter = new Mock<IIdentificationFormatter>(MockBehavior.Strict);
        private readonly Mock<ILogWriter> logger = new Mock<ILogWriter>(MockBehavior.Strict);
        private readonly PopulateIdentificationFormatJsonHandler handler;

        public PopulateIdentificationFormatJsonHandlerTests()
        {
            this.handler = new PopulateIdentificationFormatJsonHandler(this.formatter.Object, this.runtime.CreateExecution(), this.logger.Object);
        }

        [Fact]
        public void Constructor_NullFormatter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateIdentificationFormatJsonHandler(null, this.runtime.CreateExecution(), this.logger.Object));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateIdentificationFormatJsonHandler(this.formatter.Object, null, this.logger.Object));
        }

        [Fact]
        public void Constructor_NullLogger_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateIdentificationFormatJsonHandler(this.formatter.Object, this.runtime.CreateExecution(), null));
        }

        [Theory]
        [InlineData("Create")]
        [InlineData("create")]
        public void Execute_OnCreate_PassesTheTargetsJsonWithoutAPreImage(string message)
        {
            var target = Notification(CommodityJson, IdentificationJson);
            this.ForPreOperation(message).WithTarget(target).WithPreImage("PreImage", Notification("[{'complementID':9}]", "[{'complementID':9}]"));
            FormatIdentificationContext context = null;
            this.formatter
                .Setup(value => value.Format(It.IsAny<FormatIdentificationContext>()))
                .Callback<FormatIdentificationContext>(value => context = value)
                .Returns(new IdentificationFormatResult());

            this.handler.Execute();

            Assert.Equal(CommodityJson, context.CommodityComplementsJson);
            Assert.Equal(IdentificationJson, context.IdentificationJson);
            Assert.True(context.HoldsCommodityComplements);
        }

        [Theory]
        [InlineData("Update")]
        [InlineData("UPDATE")]
        public void Execute_OnUpdate_PassesThePreImageForAttributesTheTargetLacks(string message)
        {
            var target = Notification(identification: IdentificationJson);
            this.ForPreOperation(message).WithTarget(target).WithPreImage("PreImage", Notification(CommodityJson, "[{'complementID':9}]"));
            FormatIdentificationContext context = null;
            this.formatter
                .Setup(value => value.Format(It.IsAny<FormatIdentificationContext>()))
                .Callback<FormatIdentificationContext>(value => context = value)
                .Returns(new IdentificationFormatResult());

            this.handler.Execute();

            Assert.Equal(CommodityJson, context.CommodityComplementsJson);
            Assert.Equal(IdentificationJson, context.IdentificationJson);
            Assert.False(context.HoldsCommodityComplements);
        }

        [Fact]
        public void Execute_WithAResult_WritesEachValueItHoldsToTheTarget()
        {
            var target = Notification(CommodityJson, IdentificationJson);
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<FormatIdentificationContext>())).Returns(new IdentificationFormatResult
            {
                FormattedCommodityComplements = "complements",
                FormattedIdentification = "identification",
                CommodityIdTypes = "types",
                NumberOfAnimals = 4,
                Weight = "5 kg",
            });

            this.handler.Execute();

            Assert.Equal("complements", target.defraimp_FormattedCommodityComplementsText);
            Assert.Equal("identification", target.defraimp_FormattedIdentificationofAnimalsText);
            Assert.Equal("types", target.defraimp_CommodityIDTypes);
            Assert.Equal(4, target.defraimp_commoditiesnumberofanimals);
            Assert.Equal("5 kg", target.defraimp_Weight);
        }

        [Fact]
        public void Execute_WithEmptyValues_WritesThem()
        {
            var target = Notification(CommodityJson, IdentificationJson);
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<FormatIdentificationContext>())).Returns(new IdentificationFormatResult
            {
                FormattedCommodityComplements = string.Empty,
                CommodityIdTypes = string.Empty,
            });

            this.handler.Execute();

            Assert.Equal(string.Empty, target.defraimp_FormattedCommodityComplementsText);
            Assert.Equal(string.Empty, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WithAnEmptyResult_LeavesTheTargetUnchanged()
        {
            var target = Notification(CommodityJson, IdentificationJson);
            var before = target.Attributes.Count;
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<FormatIdentificationContext>())).Returns(new IdentificationFormatResult());

            this.handler.Execute();

            Assert.Equal(before, target.Attributes.Count);
        }

        [Fact]
        public void Execute_WithALateBoundTarget_WritesTheValuesOnTheTarget()
        {
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());
            target[defraimp_ImporterNotification.Fields.defraimp_IdentificationOfAnimalsText] = IdentificationJson;
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<FormatIdentificationContext>())).Returns(new IdentificationFormatResult { NumberOfAnimals = 3, Weight = "1" });

            this.handler.Execute();

            Assert.Equal(3, target[defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals]);
            Assert.Equal("1", target[defraimp_ImporterNotification.Fields.defraimp_Weight]);
        }

        [Fact]
        public void Execute_WhenFormattingFailed_WritesThePartialValuesThenTheFailureTextAndTracesTheFailure()
        {
            var failure = new FormatException("Bad number.");
            var target = Notification(CommodityJson, IdentificationJson);
            target.defraimp_CommodityIDTypes = "Existing";
            this.ForPreOperation("Create").WithTarget(target);
            this.formatter.Setup(value => value.Format(It.IsAny<FormatIdentificationContext>())).Returns(new IdentificationFormatResult
            {
                FormattedCommodityComplements = "complements",
                Weight = "2",
                Failure = failure,
            });
            this.logger.Setup(value => value.Log(Severity.Error, nameof(PopulateIdentificationFormatJson), It.Is<string>(message => message.StartsWith("Bad number." + Environment.NewLine, StringComparison.Ordinal))));

            this.handler.Execute();

            Assert.Equal("complements", target.defraimp_FormattedCommodityComplementsText);
            Assert.Equal("2", target.defraimp_Weight);
            Assert.Equal(FailureText, target.defraimp_CommodityIDTypes);
            this.logger.Verify(value => value.Log(Severity.Error, nameof(PopulateIdentificationFormatJson), It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public void Execute_WhenTheFormatterThrows_DoesNotCatchIt()
        {
            this.ForPreOperation("Create").WithTarget(Notification(CommodityJson, IdentificationJson));
            this.formatter.Setup(value => value.Format(It.IsAny<FormatIdentificationContext>())).Throws(new InvalidOperationException("The formatter failed."));

            var exception = Assert.Throws<InvalidOperationException>(() => this.handler.Execute());

            Assert.Equal("The formatter failed.", exception.Message);
        }

        [Fact]
        public void Execute_WhenTheTargetIsMissing_Throws()
        {
            this.ForPreOperation("Create").WithoutTarget();

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_WhenTheTargetIsNotAnEntity_Throws()
        {
            this.ForPreOperation("Create");
            this.runtime.InputParameters[PluginInputParameters.Target] = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_UnsupportedMessage_Throws()
        {
            this.ForPreOperation("Delete").WithTarget(Notification(CommodityJson, IdentificationJson));

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_OtherEntity_Throws()
        {
            this.runtime.ForStep("Create", "account", PluginStages.PreOperation, PluginModes.Synchronous).WithTarget(Notification(CommodityJson, IdentificationJson));

            this.AssertFailsWithoutFormatting();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PostOperation)]
        public void Execute_StageOtherThanPreOperation_Throws(int stage)
        {
            this.runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(Notification(CommodityJson, IdentificationJson));

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_AsynchronousMode_Throws()
        {
            this.runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Asynchronous).WithTarget(Notification(CommodityJson, IdentificationJson));

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_OnUpdateWithoutThePreImage_Throws()
        {
            this.ForPreOperation("Update").WithTarget(Notification(CommodityJson, IdentificationJson));

            this.AssertFailsWithoutFormatting();
        }

        [Fact]
        public void Execute_OnUpdateWithAPreImageUnderAnotherName_Throws()
        {
            this.ForPreOperation("Update").WithTarget(Notification(CommodityJson, IdentificationJson)).WithPreImage("Image", Notification(CommodityJson, IdentificationJson));

            this.AssertFailsWithoutFormatting();
        }

        private static defraimp_ImporterNotification Notification(string commodityComplements = null, string identification = null)
        {
            var notification = new defraimp_ImporterNotification { Id = Guid.NewGuid() };
            if (commodityComplements != null)
            {
                notification.defraimp_CommodityComplementsText = commodityComplements;
            }

            if (identification != null)
            {
                notification.defraimp_IdentificationOfAnimalsText = identification;
            }

            return notification;
        }

        private PluginRuntime ForPreOperation(string message)
        {
            return this.runtime.ForStep(message, defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous);
        }

        private void AssertFailsWithoutFormatting()
        {
            Assert.Throws<InvalidOperationException>(() => this.handler.Execute());
            this.formatter.Verify(value => value.Format(It.IsAny<FormatIdentificationContext>()), Times.Never);
        }
    }
}
