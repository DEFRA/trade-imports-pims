namespace Defra.Imports.UnitTests.Application.RiskAssessments
{
    using System;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.RiskAssessments;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The behaviour of the assessor is proved through the activity, in RandomRiskAssessmentTests. These cases check
    // only that the assessor refuses missing dependencies.
    public sealed class RandomRiskAssessorTests
    {
        [Fact]
        public void Constructor_NullDependency_ThrowsArgumentNullException()
        {
            var service = new Mock<IOrganizationService>(MockBehavior.Strict).Object;
            var context = new ImportsContext(service);
            var riskLevels = new ImportRiskLevelQueries(context);
            var autonumbers = new AutonumberCounters(new AutonumberQueries(context), service);
            var configuration = new ConfigurationParameterQueries(context);

            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessor(null, riskLevels, autonumbers, configuration));
            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessor(service, null, autonumbers, configuration));
            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessor(service, riskLevels, null, configuration));
            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessor(service, riskLevels, autonumbers, null));
        }
    }
}
