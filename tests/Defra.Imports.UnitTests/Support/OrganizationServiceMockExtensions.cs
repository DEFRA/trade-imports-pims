namespace Defra.Imports.UnitTests.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.Xrm.Sdk;
    using Moq;

    internal static class OrganizationServiceMockExtensions
    {
        // Accepts every Associate call on a strict service and records it, so a test can assert on the table, record,
        // relationship and related records sent. Associate has one shape, so the same set-up serves a legacy and a
        // migrated component.
        public static IList<AssociateCall> RecordsAssociations(this Mock<IOrganizationService> service)
        {
            var calls = new List<AssociateCall>();
            service
                .Setup(value => value.Associate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Callback<string, Guid, Relationship, EntityReferenceCollection>(
                    (entityName, entityId, relationship, related) => calls.Add(new AssociateCall(entityName, entityId, relationship, related.ToList())));
            return calls;
        }
    }
}
