namespace Defra.Imports.UnitTests.Application.IdentificationFormatting
{
    using System;
    using Defra.Imports.Application.IdentificationFormatting;
    using Defra.Imports.Dataverse.Projections;
    using Xunit;

    // The cases of the use case are proved through the plug-in. These cover what is awkward to reach through it:
    // the service's own contract, which is that a failure is returned with the values produced before it.
    public sealed class IdentificationFormatterTests
    {
        private readonly IdentificationFormatter formatter = new IdentificationFormatter();

        [Fact]
        public void Format_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => this.formatter.Format(null));
        }

        [Fact]
        public void Format_WithNoJson_ReturnsAnEmptyResult()
        {
            var result = this.formatter.Format(new FormatIdentificationContext(null, null, false));

            Assert.Null(result.FormattedCommodityComplements);
            Assert.Null(result.FormattedIdentification);
            Assert.Null(result.CommodityIdTypes);
            Assert.Null(result.NumberOfAnimals);
            Assert.Null(result.Weight);
            Assert.Null(result.Failure);
        }

        [Fact]
        public void Format_WithCommodityComplementsFromThePreImageOnly_DoesNotFormatThem()
        {
            var result = this.formatter.Format(new FormatIdentificationContext("[{'commodityID':'A','complementID':1}]", null, false));

            Assert.Null(result.FormattedCommodityComplements);
            Assert.Null(result.Failure);
        }

        [Fact]
        public void Format_WhenTheIdentificationFails_ReturnsTheFailureAndTheValuesProducedBeforeIt()
        {
            var json = "[{'complementID':1,'keyDataPair':[{'key':'imp_weight','data':'5'},{'key':'quantity','data':'many'}]}]";

            var result = this.formatter.Format(new FormatIdentificationContext("[{'commodityID':'A','complementID':1}]", json, true));

            Assert.IsType<FormatException>(result.Failure);
            Assert.NotNull(result.FormattedCommodityComplements);
            Assert.Equal("5", result.Weight);
            Assert.Null(result.FormattedIdentification);
            Assert.Null(result.CommodityIdTypes);
            Assert.Null(result.NumberOfAnimals);
        }

        [Fact]
        public void Format_WhenTheCommodityComplementsFail_ReturnsTheFailureAndNothingElse()
        {
            var result = this.formatter.Format(new FormatIdentificationContext("not json", "[{'complementID':1}]", true));

            Assert.NotNull(result.Failure);
            Assert.Null(result.FormattedCommodityComplements);
            Assert.Null(result.FormattedIdentification);
        }

        [Fact]
        public void Format_WithAJsonNullList_ReturnsAFailure()
        {
            var result = this.formatter.Format(new FormatIdentificationContext("null", null, true));

            Assert.IsType<NullReferenceException>(result.Failure);
        }
    }
}
