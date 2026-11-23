namespace Defra.Imports.Application.FieldMapping
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <inheritdoc/>
    public sealed class ImportRecordPopulator : IImportRecordPopulator
    {
        private readonly IOrganizationService service;
        private readonly IRecordFieldMapper fieldMapper;

        /// <summary>Initializes a new instance of the <see cref="ImportRecordPopulator"/> class.</summary>
        /// <param name="service">The current invocation's organisation service, used to read the match record and the mapping file.</param>
        /// <param name="fieldMapper">The service that copies the fields.</param>
        public ImportRecordPopulator(IOrganizationService service, IRecordFieldMapper fieldMapper)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.fieldMapper = fieldMapper ?? throw new ArgumentNullException(nameof(fieldMapper));
        }

        /// <inheritdoc/>
        public void PopulateFromItahc(EntityReference matchRecord, EntityReference itahc, EntityReference importRecord, EntityReference mappingWebResource, bool overwriteExisting)
        {
            var matchRecordEntity = this.RetrieveMatchRecord(matchRecord);
            var mappingXml = MatchMappingXml.ForItahc(matchRecordEntity, WebResourceXml.Read(this.service, mappingWebResource));
            this.fieldMapper.MapUsingXml(itahc, importRecord, mappingXml, overwriteExisting);
        }

        /// <inheritdoc/>
        public void PopulateFromImporterNotification(EntityReference matchRecord, EntityReference importerNotification, EntityReference importRecord, EntityReference mappingWebResource, bool overwriteExisting)
        {
            var matchRecordEntity = this.RetrieveMatchRecord(matchRecord);
            var mappingXml = MatchMappingXml.ForImporterNotification(matchRecordEntity, WebResourceXml.Read(this.service, mappingWebResource));
            this.fieldMapper.MapUsingXml(importerNotification, importRecord, mappingXml, overwriteExisting);
        }

        private defraimp_matchrecord RetrieveMatchRecord(EntityReference matchRecord)
        {
            // The match record is read from its own table, whatever table the reference names, as the legacy activities
            // did. The reads are in the order of the legacy activities: the match record, then the mapping file.
            return this.service
                .Retrieve(
                    defraimp_matchrecord.EntityLogicalName,
                    matchRecord.Id,
                    new ColumnSet(
                        defraimp_matchrecord.Fields.defraimp_CopyConsigneeFrom,
                        defraimp_matchrecord.Fields.defraimp_CopyConsignorFrom,
                        defraimp_matchrecord.Fields.defraimp_CopyPlaceofDestinationFrom,
                        defraimp_matchrecord.Fields.defraimp_CopyPlaceofOriginFrom,
                        defraimp_matchrecord.Fields.defraimp_CopyTransporterFrom,
                        defraimp_matchrecord.Fields.defraimp_CopyCommodityFrom))
                .ToEntity<defraimp_matchrecord>();
        }
    }
}
