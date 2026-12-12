namespace Defra.Imports.Application.FieldMapping
{
    using System;
    using System.Linq;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <inheritdoc/>
    public sealed class RecordFieldMapper : IRecordFieldMapper
    {
        private const string WebResourceContentColumn = "content";

        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="RecordFieldMapper"/> class.</summary>
        /// <param name="service">The current invocation's organisation service.</param>
        public RecordFieldMapper(IOrganizationService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc/>
        public void MapUsingWebResource(EntityReference source, EntityReference target, EntityReference mappingWebResource, bool overwriteExisting)
        {
            var webResource = this.service.Retrieve(mappingWebResource.LogicalName, mappingWebResource.Id, new ColumnSet(WebResourceContentColumn));

            if (webResource.Attributes.Contains(WebResourceContentColumn))
            {
                // TODO: the web resource is read a second time to decode its content, although the first read already
                // holds it. This is preserved from the legacy logic, which made both reads, and should be investigated.
                var mappingXml = WebResourceXml.Read(this.service, mappingWebResource);
                this.MapUsingXml(source, target, mappingXml, overwriteExisting);
            }
        }

        /// <inheritdoc/>
        public void MapUsingXml(EntityReference source, EntityReference target, string mappingXml, bool overwriteExisting)
        {
            if (string.IsNullOrEmpty(mappingXml))
            {
                return;
            }

            var fieldMappingConfig = new FieldMappingConfigParser().ParseMappingConfig(mappingXml);
            if (fieldMappingConfig.Count == 0)
            {
                return;
            }

            // The source is read before the target, and each is read with only the columns that the mapping names.
            var entityToMapFrom = this.Retrieve(source, fieldMappingConfig.Keys.ToArray());
            var entityToMapTo = this.Retrieve(target, fieldMappingConfig.Values.ToArray());

            var genericEntityMapper = new GenericEntityMapper<Entity, Entity>(fieldMappingConfig);
            entityToMapTo = overwriteExisting
                ? genericEntityMapper.MapAllFields(entityToMapFrom, entityToMapTo)
                : genericEntityMapper.MapEmptyFields(entityToMapFrom, entityToMapTo);

            // The record that was read is updated whole, so the update carries the values of the mapped columns that the
            // target already held as well as the values that were copied.
            this.service.Update(entityToMapTo);
        }

        private Entity Retrieve(EntityReference reference, string[] columns)
        {
            return this.service.Retrieve(reference.LogicalName, reference.Id, new ColumnSet(columns.Where(column => column != null).Distinct().ToArray()));
        }
    }
}
