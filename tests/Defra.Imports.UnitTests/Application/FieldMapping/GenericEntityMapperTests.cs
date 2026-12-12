namespace Defra.Imports.UnitTests.Application.FieldMapping
{
    using System;
    using System.Collections.Generic;
    using Defra.Imports.Application.FieldMapping;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Xunit;

    public sealed class GenericEntityMapperTests
    {
        private readonly GenericEntityMapper<defraimp_itahc, defraimp_importapplication> genericEntityMapper;

        public GenericEntityMapperTests()
        {
            var fieldsToMap = new Dictionary<string, string>
            {
                { "defraimp_consignorname", "defraimp_importerorganisation" },
                { "defraimp_consignoraddressstreet", "defraimp_importeraddress1" },
                { "defraimp_consignoraddresspostcode", "defraimp_importeraddresspostcode" },
                { "defraimp_consignoraddresscity", "defraimp_importeraddresscity" },
                { "defraimp_consignoraddresscountryid", "defraimp_importeraddresscountryid" },
            };

            this.genericEntityMapper = new GenericEntityMapper<defraimp_itahc, defraimp_importapplication>(fieldsToMap);
        }

        [Fact]
        public void MapAllFields_AnItahcWithValidFieldsAndAnImportRecord_ShouldMapAllFieldsInMappingConfig()
        {
            var itahcToMapFrom = CreateItahc();

            var importRecordToMapTo = this.genericEntityMapper.MapAllFields(itahcToMapFrom, new defraimp_importapplication());

            Assert.Equal(itahcToMapFrom.defraimp_ConsignorName, importRecordToMapTo.defraimp_ImporterOrganisation);
            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressStreet, importRecordToMapTo.defraimp_ImporterAddress1);
            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressPostcode, importRecordToMapTo.defraimp_ImporterAddressPostcode);
            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressCity, importRecordToMapTo.defraimp_ImporterAddressCity);
            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressCountryId, importRecordToMapTo.defraimp_ImporterAddressCountryID);
        }

        [Fact]
        public void MapAllFields_AnItahcWithValidFieldsAndAnImportRecord_ShouldNotMapFieldNotInFieldsToMap()
        {
            var itahcToMapFrom = CreateItahc();
            var originalImportRecordDestinationName = "Destination Organisation";
            var importRecordToMapTo = new defraimp_importapplication
            {
                defraimp_PlaceofDestinationOrganisation = originalImportRecordDestinationName,
            };

            importRecordToMapTo = this.genericEntityMapper.MapAllFields(itahcToMapFrom, importRecordToMapTo);

            Assert.Equal(originalImportRecordDestinationName, importRecordToMapTo.defraimp_PlaceofDestinationOrganisation);
        }

        [Fact]
        public void MapEmptyFields_AnItahcWithValidFieldsAndAnImportRecord_ShouldOnlyPopulateEmptyFields()
        {
            var itahcToMapFrom = CreateItahc();
            var originalImportRecordOrganisation = "Destination Organisation";
            var importRecordToMapTo = new defraimp_importapplication
            {
                defraimp_ImporterOrganisation = originalImportRecordOrganisation,
            };

            importRecordToMapTo = this.genericEntityMapper.MapEmptyFields(itahcToMapFrom, importRecordToMapTo);

            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressStreet, importRecordToMapTo.defraimp_ImporterAddress1);
            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressPostcode, importRecordToMapTo.defraimp_ImporterAddressPostcode);
            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressCity, importRecordToMapTo.defraimp_ImporterAddressCity);
            Assert.Equal(itahcToMapFrom.defraimp_ConsignorAddressCountryId, importRecordToMapTo.defraimp_ImporterAddressCountryID);

            Assert.Equal(originalImportRecordOrganisation, importRecordToMapTo.defraimp_ImporterOrganisation);
        }

        private static defraimp_itahc CreateItahc()
        {
            return new defraimp_itahc
            {
                defraimp_ConsignorName = "Importer Name",
                defraimp_ConsignorAddressStreet = "40 Holborn Viaduct",
                defraimp_ConsignorAddressPostcode = "EC1N 2PB",
                defraimp_ConsignorAddressCity = "London",
                defraimp_ConsignorAddressCountryId = new EntityReference("defra_country", Guid.NewGuid()),
            };
        }
    }
}
