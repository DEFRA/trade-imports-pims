namespace Defra.Imports.UnitTests.Plugins.ImportApplication
{
    using System;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImportApplication;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Defra.Imports.UnitTests.Support;
    using Xunit;

    public sealed class ImporterNotificationCountManagerHandlerTests : PrimaryRecordCounterHandlerTestsBase
    {
        [Fact]
        public void Constructor_NullCounter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImporterNotificationCountManagerHandler(null, new PluginRuntime().CreateExecution()));
        }

        [Fact]
        public void Constructor_NullExecution_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImporterNotificationCountManagerHandler(this.Counter, null));
        }

        protected override IPluginHandler CreateHandler(IPluginExecution execution)
        {
            return new ImporterNotificationCountManagerHandler(this.Counter, execution);
        }
    }
}
