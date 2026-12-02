namespace Defra.Imports.UnitTests.Application.CommodityIdTypes
{
    using System;
    using Defra.Imports.Application.CommodityIdTypes;
    using Defra.Imports.Dataverse.Projections;
    using Xunit;

    // The entry point tests cover the formatting rules. These cover the service contract and the branches that are
    // awkward to reach through the plug-in.
    public sealed class CommodityIdTypesFormatterTests
    {
        private const string Animals = "{'IdentificationParameterSet':{'IdentificationParameter':[{'Key':'age','Data':'2'}]}}";

        private readonly CommodityIdTypesFormatter formatter = new CommodityIdTypesFormatter();

        [Fact]
        public void Format_NullTarget_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => this.formatter.Format(null, null));
        }

        [Fact]
        public void Format_WithNoPreImage_UsesTheTargetAlone()
        {
            var result = this.formatter.Format(new CommodityIdTypesContext(null, Animals, "Bos taurus"), null);

            Assert.Equal("SpeciesName: Bos taurus; age: 2; ", result);
        }

        [Fact]
        public void Format_WithNoIdentificationOfAnimalsAnywhere_ReturnsNull()
        {
            var result = this.formatter.Format(
                new CommodityIdTypesContext("{'CommodityComplement':{}}", null, "Bos taurus"),
                new CommodityIdTypesContext(null, string.Empty, null));

            Assert.Null(result);
        }

        [Fact]
        public void Format_WithAnEmptyListOfSets_ReturnsAnEmptyString()
        {
            var result = this.formatter.Format(new CommodityIdTypesContext(null, "{'IdentificationParameterSet':[]}", null), null);

            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void Format_TakesEachValueFromTheTargetBeforeThePreImage()
        {
            var result = this.formatter.Format(
                new CommodityIdTypesContext(null, Animals, "From target"),
                new CommodityIdTypesContext(null, "{'IdentificationParameterSet':{'IdentificationParameter':[{'Key':'age','Data':'9'}]}}", "From image"));

            Assert.Equal("SpeciesName: From target; age: 2; ", result);
        }

        [Fact]
        public void Format_WithMalformedIdentificationOfAnimals_Throws()
        {
            Assert.ThrowsAny<Exception>(() => this.formatter.Format(new CommodityIdTypesContext(null, "not json", null), null));
        }

        [Fact]
        public void Format_WithMalformedComplementsAndNoIdentificationOfAnimals_Throws()
        {
            Assert.ThrowsAny<Exception>(() => this.formatter.Format(new CommodityIdTypesContext("not json", null, null), null));
        }
    }
}
