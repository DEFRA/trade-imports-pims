namespace Defra.Imports.Application.FetchXml
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Logging;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class PotentialRelatedImportRecordAssociator : IPotentialRelatedImportRecordAssociator
    {
        private const string Tag = nameof(PotentialRelatedImportRecordAssociator);

        private readonly IFetchXmlTemplateFetcher fetcher;
        private readonly IOrganizationService service;
        private readonly ILogWriter logWriter;

        /// <summary>Initializes a new instance of the <see cref="PotentialRelatedImportRecordAssociator"/> class.</summary>
        /// <param name="fetcher">Completes the FetchXML and runs it.</param>
        /// <param name="service">The organisation service used to associate the records.</param>
        /// <param name="logWriter">The log writer.</param>
        public PotentialRelatedImportRecordAssociator(IFetchXmlTemplateFetcher fetcher, IOrganizationService service, ILogWriter logWriter)
        {
            this.fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.logWriter = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
        }

        /// <inheritdoc/>
        public void Associate(EntityReference primaryEntity, EntityReference itahc, EntityReference importerNotification)
        {
            if (itahc == null)
            {
                throw new ArgumentNullException(nameof(itahc));
            }

            if (importerNotification == null)
            {
                throw new ArgumentNullException(nameof(importerNotification));
            }

            // TODO: the names are placed in the XML as they are, without escaping, so a name with an apostrophe or
            // markup gives a fetch that is malformed or altered. This is preserved from the legacy activity and
            // should be investigated.
            var fetchXml =
                $"<fetch version='1.0' output-format='xml - platform' mapping='logical' distinct='false'>" +
                $"<entity name='{defraimp_importapplication.EntityLogicalName}'>" +
                $"<filter type='or'>" +
                $"<condition attribute='defraimp_primaryitahcid' operator='eq' uiname='{itahc.Name}' uitype='defraimp_itahc' value='{{{itahc.Id}}}' />" +
                $"<condition attribute='defraimp_primaryimporternotificationid' operator='eq' uiname='{importerNotification.Name}' uitype='defraimp_importernotification' value='{{{importerNotification.Id}}}'/>" +
                $"</filter></entity></fetch>";

            this.logWriter.Log(Severity.Info, Tag, $"Called to make request: {fetchXml}");

            var records = this.fetcher.Fetch(fetchXml, primaryEntity);
            if (records.Count == 0)
            {
                return;
            }

            var related = new EntityReferenceCollection(records.Select(record => new EntityReference(record.LogicalName, record.Id)).ToList());
            this.service.Associate(
                primaryEntity.LogicalName,
                primaryEntity.Id,
                new Relationship(nameof(defraimp_PotentiallyRelatedImportRecords)),
                related);
        }
    }
}
