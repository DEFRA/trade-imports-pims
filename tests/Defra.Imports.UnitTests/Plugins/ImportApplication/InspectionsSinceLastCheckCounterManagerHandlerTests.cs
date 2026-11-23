namespace Defra.Imports.UnitTests.Plugins.ImportApplication
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImportApplication;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Defra.Imports.UnitTests.Support;
    using Xunit;

    public sealed class InspectionsSinceLastCheckCounterManagerHandlerTests : CounterManagerHandlerTestsBase
    {
        [Fact]
        public void Constructor_NullCounter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new InspectionsSinceLastCheckCounterManagerHandler(null, new PluginRuntime().CreateExecution()));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new InspectionsSinceLastCheckCounterManagerHandler(this.Counter, null));
        }

        // The plug-in is registered for Update only.
        [Theory]
        [InlineData("Create")]
        [InlineData("Delete")]
        public void Execute_CreateOrDelete_Throws(string message)
        {
            var image = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.Runtime.ForUpdate(image, image);
            this.Runtime.ForRegisteredStep(message, new defraimp_importapplication { Id = image.Id });

            Assert.Throws<InvalidOperationException>(() => this.CreateHandler(this.Runtime.CreateExecution()).Execute());
            Assert.Empty(this.Counter.Calls);
        }

        protected override IPluginHandler CreateHandler(IPluginExecution execution)
        {
            return new InspectionsSinceLastCheckCounterManagerHandler(this.Counter, execution);
        }
    }
}
