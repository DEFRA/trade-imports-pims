namespace Defra.Imports.UnitTests.Workflows.FetchXml
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;

    // A test-local stand-in for the two reads the FetchXML activities make: Retrieve of the primary record for the
    // placeholders, and RetrieveMultiple of a FetchExpression. The shared ReturnsRecords answers QueryExpression reads
    // only, so these activities need their own. A read that a test did not set up fails the strict service, which
    // proves that it was not made. Calls are recorded in the order they arrive.
    internal sealed class FetchXmlDataverse
    {
        private readonly Mock<IOrganizationService> service;

        public FetchXmlDataverse(Mock<IOrganizationService> service)
        {
            this.service = service;
        }

        // Every call in order, as "Retrieve", "RetrieveMultiple" or "Associate".
        public IList<string> Calls { get; } = new List<string>();

        public IList<string> FetchXml { get; } = new List<string>();

        public IList<RetrieveCall> Retrieves { get; } = new List<RetrieveCall>();

        // Answers the fetch with the records, in order.
        public FetchXmlDataverse WithResults(params Entity[] records)
        {
            this.service
                .Setup(value => value.RetrieveMultiple(It.Is<QueryBase>(query => query is FetchExpression)))
                .Callback<QueryBase>(query =>
                {
                    this.Calls.Add("RetrieveMultiple");
                    this.FetchXml.Add(((FetchExpression)query).Query);
                })
                .Returns(new EntityCollection(records.ToList()));
            return this;
        }

        // Fails the fetch.
        public FetchXmlDataverse WithFailingFetch(Exception failure)
        {
            this.service
                .Setup(value => value.RetrieveMultiple(It.Is<QueryBase>(query => query is FetchExpression)))
                .Callback<QueryBase>(query =>
                {
                    this.Calls.Add("RetrieveMultiple");
                    this.FetchXml.Add(((FetchExpression)query).Query);
                })
                .Throws(failure);
            return this;
        }

        // Answers the read of the primary record that supplies the placeholder values.
        public FetchXmlDataverse WithPrimaryRecord(Entity record)
        {
            this.service
                .Setup(value => value.Retrieve(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<ColumnSet>()))
                .Callback<string, Guid, ColumnSet>((name, id, columns) =>
                {
                    this.Calls.Add("Retrieve");
                    this.Retrieves.Add(new RetrieveCall(name, id, columns.Columns.ToList()));
                })
                .Returns(record);
            return this;
        }

        // Fails the read of the primary record.
        public FetchXmlDataverse WithFailingPrimaryRecord(Exception failure)
        {
            this.service
                .Setup(value => value.Retrieve(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<ColumnSet>()))
                .Callback<string, Guid, ColumnSet>((name, id, columns) =>
                {
                    this.Calls.Add("Retrieve");
                    this.Retrieves.Add(new RetrieveCall(name, id, columns.Columns.ToList()));
                })
                .Throws(failure);
            return this;
        }

        // Accepts every Associate and records it in the call order.
        public IList<AssociateRequest> AcceptsAssociations()
        {
            var requests = new List<AssociateRequest>();
            this.service
                .Setup(value => value.Associate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Callback<string, Guid, Relationship, EntityReferenceCollection>((name, id, relationship, related) =>
                {
                    this.Calls.Add("Associate");
                    requests.Add(new AssociateRequest(name, id, relationship.SchemaName, related.ToList()));
                });
            return requests;
        }

        // Fails every Associate.
        public void FailsAssociations(Exception failure)
        {
            this.service
                .Setup(value => value.Associate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Callback<string, Guid, Relationship, EntityReferenceCollection>((name, id, relationship, related) => this.Calls.Add("Associate"))
                .Throws(failure);
        }

        internal sealed class RetrieveCall
        {
            public RetrieveCall(string entityName, Guid id, IReadOnlyList<string> columns)
            {
                this.EntityName = entityName;
                this.Id = id;
                this.Columns = columns;
            }

            public string EntityName { get; }

            public Guid Id { get; }

            public IReadOnlyList<string> Columns { get; }
        }

        internal sealed class AssociateRequest
        {
            public AssociateRequest(string entityName, Guid id, string relationship, IReadOnlyList<EntityReference> related)
            {
                this.EntityName = entityName;
                this.Id = id;
                this.Relationship = relationship;
                this.Related = related;
            }

            public string EntityName { get; }

            public Guid Id { get; }

            public string Relationship { get; }

            public IReadOnlyList<EntityReference> Related { get; }
        }
    }
}
