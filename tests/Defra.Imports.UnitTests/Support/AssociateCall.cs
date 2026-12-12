namespace Defra.Imports.UnitTests.Support
{
    using System;
    using System.Collections.Generic;
    using Microsoft.Xrm.Sdk;

    // One Associate request as the service received it.
    internal sealed class AssociateCall
    {
        public AssociateCall(string entityName, Guid entityId, Relationship relationship, IReadOnlyList<EntityReference> relatedEntities)
        {
            this.EntityName = entityName;
            this.EntityId = entityId;
            this.Relationship = relationship;
            this.RelatedEntities = relatedEntities;
        }

        public string EntityName { get; }

        public Guid EntityId { get; }

        public Relationship Relationship { get; }

        public IReadOnlyList<EntityReference> RelatedEntities { get; }
    }
}
