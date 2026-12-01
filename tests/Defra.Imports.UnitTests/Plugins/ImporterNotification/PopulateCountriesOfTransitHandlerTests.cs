namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class PopulateCountriesOfTransitHandlerTests
    {
        private const string States = "GB,FR";

        private readonly Guid notificationId = Guid.NewGuid();
        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly Mock<ICountriesOfTransitReplacer> replacer = new Mock<ICountriesOfTransitReplacer>(MockBehavior.Strict);
        private readonly PopulateCountriesOfTransitHandler handler;

        public PopulateCountriesOfTransitHandlerTests()
        {
            this.handler = new PopulateCountriesOfTransitHandler(this.replacer.Object, this.runtime.CreateExecution());
        }

        [Fact]
        public void Constructor_NullReplacer_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateCountriesOfTransitHandler(null, this.runtime.CreateExecution()));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateCountriesOfTransitHandler(this.replacer.Object, null));
        }

        [Theory]
        [InlineData("Create", PluginModes.Asynchronous)]
        [InlineData("create", PluginModes.Asynchronous)]
        [InlineData("Update", PluginModes.Synchronous)]
        public void Execute_OnTheRegisteredSteps_PassesTheTargetsIdentifierAndStatesToTheReplacer(string message, int mode)
        {
            this.ForPostOperation(message, mode).WithTarget(this.Notification(States));
            this.replacer.Setup(value => value.Replace(this.notificationId, States));

            this.handler.Execute();

            this.replacer.Verify(value => value.Replace(this.notificationId, States), Times.Once);
        }

        [Fact]
        public void Execute_WhenTheTargetHasNoStates_PassesNullToTheReplacer()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(new defraimp_ImporterNotification { Id = this.notificationId });
            this.replacer.Setup(value => value.Replace(this.notificationId, null));

            this.handler.Execute();

            this.replacer.Verify(value => value.Replace(this.notificationId, null), Times.Once);
        }

        [Fact]
        public void Execute_WithALateBoundTarget_PassesTheTargetsIdentifierAndStatesToTheReplacer()
        {
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, this.notificationId);
            target[defraimp_ImporterNotification.Fields.defraimp_routetransitingstates] = States;
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(target);
            this.replacer.Setup(value => value.Replace(this.notificationId, States));

            this.handler.Execute();

            this.replacer.Verify(value => value.Replace(this.notificationId, States), Times.Once);
        }

        [Fact]
        public void Execute_DoesNotCatchTheReplacersFailure()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification(States));
            this.replacer.Setup(value => value.Replace(It.IsAny<Guid>(), It.IsAny<string>())).Throws(new InvalidOperationException("The write failed."));

            var exception = Assert.Throws<InvalidOperationException>(() => this.handler.Execute());

            Assert.Equal("The write failed.", exception.Message);
        }

        [Fact]
        public void Execute_WhenTheTargetIsMissing_Throws()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithoutTarget();

            this.AssertFailsWithoutReplacing();
        }

        [Fact]
        public void Execute_WhenTheTargetIsNotAnEntity_Throws()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous);
            this.runtime.InputParameters[PluginInputParameters.Target] = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, this.notificationId);

            this.AssertFailsWithoutReplacing();
        }

        [Fact]
        public void Execute_UnsupportedMessage_Throws()
        {
            this.ForPostOperation("Delete", PluginModes.Synchronous).WithTarget(this.Notification(States));

            this.AssertFailsWithoutReplacing();
        }

        [Fact]
        public void Execute_OtherEntity_Throws()
        {
            this.runtime.ForStep("Update", "account", PluginStages.PostOperation, PluginModes.Synchronous).WithTarget(this.Notification(States));

            this.AssertFailsWithoutReplacing();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PreOperation)]
        public void Execute_StageOtherThanPostOperation_Throws(int stage)
        {
            this.runtime.ForStep("Update", defraimp_ImporterNotification.EntityLogicalName, stage, PluginModes.Synchronous).WithTarget(this.Notification(States));

            this.AssertFailsWithoutReplacing();
        }

        [Theory]
        [InlineData("Create", PluginModes.Synchronous)]
        [InlineData("Update", PluginModes.Asynchronous)]
        public void Execute_ModeThatDoesNotMatchTheMessagesRegistration_Throws(string message, int mode)
        {
            this.ForPostOperation(message, mode).WithTarget(this.Notification(States));

            this.AssertFailsWithoutReplacing();
        }

        private PluginRuntime ForPostOperation(string message, int mode)
        {
            return this.runtime.ForStep(message, defraimp_ImporterNotification.EntityLogicalName, PluginStages.PostOperation, mode);
        }

        private defraimp_ImporterNotification Notification(string states)
        {
            return new defraimp_ImporterNotification { Id = this.notificationId, defraimp_routetransitingstates = states };
        }

        private void AssertFailsWithoutReplacing()
        {
            Assert.Throws<InvalidOperationException>(() => this.handler.Execute());
            this.replacer.Verify(value => value.Replace(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        }
    }
}
