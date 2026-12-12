namespace Defra.Imports.UnitTests.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Xunit;

    // The handler tests of the three counter manager plug-ins. Each handler checks its step, projects the images and
    // makes one call, so the cases are the same apart from the messages a plug-in is registered for. The Create and
    // Delete cases are in the base class of the two plug-ins that are registered for them.
    public abstract class CounterManagerHandlerTestsBase
    {
        private const string OtherEntity = "account";

        private readonly PluginRuntime runtime = new PluginRuntime();
        private readonly RecordingCounter counter = new RecordingCounter();

        internal RecordingCounter Counter => this.counter;

        internal PluginRuntime Runtime => this.runtime;

        [Fact]
        public void Execute_Update_PassesTheProjectedImagesToTheCounter()
        {
            var placeId = Guid.NewGuid();
            var before = new defraimp_importapplication
            {
                Id = Guid.NewGuid(),
                defraimp_PrimaryITAHCId = new EntityReference(defraimp_itahc.EntityLogicalName, Guid.NewGuid()),
            };
            var after = new defraimp_importapplication
            {
                Id = before.Id,
                defraimp_PlaceofOriginid = new EntityReference(defraimp_placeoforigin.EntityLogicalName, placeId),
                defraimp_PrimaryImporterNotificationId = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid()),
                defraimp_MovetoCompletion = true,
                defraimp_InspectionOutcome = defraimp_importapplication_defraimp_inspectionoutcome.Satisfactory,
            };
            this.runtime.ForUpdate(before, after);

            this.CreateHandler(this.runtime.CreateExecution()).Execute();

            var call = Assert.Single(this.counter.Calls);
            Assert.Null(call.Before.PlaceOfOriginId);
            Assert.True(call.Before.HasPrimaryItahc);
            Assert.False(call.Before.HasPrimaryImporterNotification);
            Assert.Equal(placeId, call.After.PlaceOfOriginId);
            Assert.False(call.After.HasPrimaryItahc);
            Assert.True(call.After.HasPrimaryImporterNotification);
            Assert.True(call.After.MoveToCompletion);
            Assert.Equal(defraimp_importapplication_defraimp_inspectionoutcome.Satisfactory, call.After.InspectionOutcome);
        }

        [Fact]
        public void Execute_UpdateWithLateBoundImages_PassesTheProjectedImagesToTheCounter()
        {
            var placeId = Guid.NewGuid();
            var before = new Entity(defraimp_importapplication.EntityLogicalName) { Id = Guid.NewGuid() };
            var after = new Entity(defraimp_importapplication.EntityLogicalName) { Id = before.Id };
            after[defraimp_importapplication.Fields.defraimp_PlaceofOriginid] = new EntityReference(defraimp_placeoforigin.EntityLogicalName, placeId);
            this.runtime.ForUpdate(before, after);

            this.CreateHandler(this.runtime.CreateExecution()).Execute();

            var call = Assert.Single(this.counter.Calls);
            Assert.Null(call.Before.PlaceOfOriginId);
            Assert.Equal(placeId, call.After.PlaceOfOriginId);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        public void Execute_AtADepthOtherThanOne_DoesNotCallTheCounter(int depth)
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image, depth);

            this.CreateHandler(this.runtime.CreateExecution()).Execute();

            Assert.Empty(this.counter.Calls);
        }

        [Fact]
        public void Execute_UnsupportedMessage_Throws()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.ForRegisteredStep("Assign", new defraimp_importapplication { Id = image.Id });

            this.AssertFailsWithoutCounting();
        }

        [Fact]
        public void Execute_OtherEntity_Throws()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.ForStep(PluginMessages.Update, OtherEntity, PluginStages.PostOperation, PluginModes.Synchronous);

            this.AssertFailsWithoutCounting();
        }

        [Theory]
        [InlineData(PluginStages.PreValidation)]
        [InlineData(PluginStages.PreOperation)]
        public void Execute_StageOtherThanPostOperation_Throws(int stage)
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.ForStep(PluginMessages.Update, defraimp_importapplication.EntityLogicalName, stage, PluginModes.Synchronous);

            this.AssertFailsWithoutCounting();
        }

        [Fact]
        public void Execute_AsynchronousMode_Throws()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.ForStep(PluginMessages.Update, defraimp_importapplication.EntityLogicalName, PluginStages.PostOperation, PluginModes.Asynchronous);

            this.AssertFailsWithoutCounting();
        }

        [Fact]
        public void Execute_UpdateWithoutATarget_Throws()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.WithoutTarget();

            this.AssertFailsWithoutCounting();
        }

        [Fact]
        public void Execute_UpdateWithAnEntityReferenceTarget_Throws()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.InputParameters["Target"] = new EntityReference(defraimp_importapplication.EntityLogicalName, image.Id);

            this.AssertFailsWithoutCounting();
        }

        [Fact]
        public void Execute_UpdateWithoutAPreImage_Throws()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.PreImages.Clear();

            this.AssertFailsWithoutCounting();
        }

        [Fact]
        public void Execute_UpdateWithoutAPostImage_Throws()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image);
            this.runtime.PostImages.Clear();

            this.AssertFailsWithoutCounting();
        }

        [Fact]
        public void Execute_UpdateAtADepthAboveOneWithAStepThatDoesNotMatch_StillThrows()
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.runtime.ForUpdate(image, image, depth: 2);
            this.runtime.PostImages.Clear();

            this.AssertFailsWithoutCounting();
        }

        protected abstract IPluginHandler CreateHandler(IPluginExecution execution);

        private void AssertFailsWithoutCounting()
        {
            Assert.Throws<InvalidOperationException>(() => this.CreateHandler(this.runtime.CreateExecution()).Execute());
            Assert.Empty(this.counter.Calls);
        }
    }
}
