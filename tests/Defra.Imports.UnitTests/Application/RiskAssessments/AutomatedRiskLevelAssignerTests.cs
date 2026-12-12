namespace Defra.Imports.UnitTests.Application.RiskAssessments
{
    using System;
    using Defra.Imports.Application.RiskAssessments;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The cases of the use case are proved through the activity, so only the construction is checked here.
    public sealed class AutomatedRiskLevelAssignerTests
    {
        [Fact]
        public void Constructor_NullDependency_ThrowsArgumentNullException()
        {
            var service = new Mock<IOrganizationService>(MockBehavior.Strict).Object;
            var registrations = new CountryCommodityRiskLevelQueries(new ImportsContext(service));

            Assert.Throws<ArgumentNullException>(() => new AutomatedRiskLevelAssigner(null, registrations));
            Assert.Throws<ArgumentNullException>(() => new AutomatedRiskLevelAssigner(service, null));
        }
    }
}
