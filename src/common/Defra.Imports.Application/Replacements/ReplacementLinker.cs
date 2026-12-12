namespace Defra.Imports.Application.Replacements
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class ReplacementLinker : IReplacementLinker
    {
        private readonly ReplacementQueries queries;
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="ReplacementLinker"/> class.</summary>
        /// <param name="queries">The Dataverse queries used to find the other record.</param>
        /// <param name="service">The service used to update both records.</param>
        public ReplacementLinker(ReplacementQueries queries, IOrganizationService service)
        {
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc/>
        public EntityReference LinkReplaced(EntityReference record, string replacedReferenceNumber)
        {
            return this.Link(record, replacedReferenceNumber, defraimp_itahc.Fields.defraimp_ReplacedById, defraimp_itahc.Fields.defraimp_ReplacesId);
        }

        /// <inheritdoc/>
        public EntityReference LinkReplacing(EntityReference record, string replacingReferenceNumber)
        {
            return this.Link(record, replacingReferenceNumber, defraimp_itahc.Fields.defraimp_ReplacesId, defraimp_itahc.Fields.defraimp_ReplacedById);
        }

        private EntityReference Link(EntityReference record, string referenceNumber, string recordLookup, string otherLookup)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            // The reference number is not checked: even a null one is read, as in the legacy plug-in.
            var otherId = this.queries.FindIdByName(record.LogicalName, referenceNumber);
            if (!otherId.HasValue)
            {
                return null;
            }

            // TODO: the legacy plug-in built this reference from an entity that held only the identifier, so it has no
            // logical name. That is preserved here. Whether Dataverse accepts it has not been observed, and it should
            // be investigated; the lookup written to the other record below does carry the logical name.
            var other = new EntityReference(null, otherId.Value);

            var recordUpdate = new Entity(record.LogicalName, record.Id);
            recordUpdate[recordLookup] = other;
            this.service.Update(recordUpdate);

            var otherUpdate = new Entity(record.LogicalName, otherId.Value);
            otherUpdate[otherLookup] = record;
            this.service.Update(otherUpdate);

            return other;
        }
    }
}
