namespace Defra.Imports.UnitTests.Plugins.Itahc
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;
    using ReplacesPlugin = Defra.Imports.Plugins.Itahc.PopulateReplacesAndReplacedBy;

    // Characterises PopulateReplacesAndReplacedBy through the plug-in, so that the same tests run before and after its
    // migration. The plug-in is registered as a post-operation, synchronous step on Create and Update of defraimp_itahc
    // and defraimp_docom. It looks up the record of the same table whose name is the replaced (or replacing) reference
    // number, and links the two records with explicit updates. The reads are answered by a test-local set-up, because the
    // two reference numbers are read with different answers; it answers a legacy RetrieveMultiple and an early-bound
    // LINQ Execute alike.
    public sealed class PopulateReplacesAndReplacedByTests : PluginTestBase<ReplacesPlugin>
    {
        private const string ReplacedReferenceField = "defraimp_replacedreferencenumber";
        private const string ReplacingReferenceField = "defraimp_replacingreferencenumber";
        private const string ReplacedByField = "defraimp_replacedbyid";
        private const string ReplacesField = "defraimp_replacesid";
        private const string NameField = "defraimp_name";

        private readonly Guid targetId = Guid.NewGuid();
        private readonly Guid foundId = Guid.NewGuid();
        private readonly List<Entity> updates = new List<Entity>();

        public PopulateReplacesAndReplacedByTests()
        {
            this.Runtime.Service
                .Setup(service => service.Update(It.IsAny<Entity>()))
                .Callback<Entity>(entity => this.updates.Add(entity));
        }

        [Theory]
        [InlineData("Create", defraimp_itahc.EntityLogicalName)]
        [InlineData("Update", defraimp_itahc.EntityLogicalName)]
        [InlineData("Create", defraimp_docom.EntityLogicalName)]
        [InlineData("Update", defraimp_docom.EntityLogicalName)]
        public void Execute_WithAReplacedReferenceThatMatches_LinksTheTwoRecords(string message, string entityName)
        {
            var target = this.Record(entityName, ReplacedReferenceField, "OLD-1");
            this.ForPostOperation(message, entityName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(entityName, this.Certificate(entityName, "OLD-1", this.foundId));

            this.Execute();

            Assert.Equal(2, this.updates.Count);
            this.AssertUpdate(this.updates[0], entityName, this.targetId, ReplacedByField, this.foundId);
            this.AssertUpdate(this.updates[1], entityName, this.foundId, ReplacesField, this.targetId);
        }

        [Theory]
        [InlineData("Create", defraimp_itahc.EntityLogicalName)]
        [InlineData("Update", defraimp_itahc.EntityLogicalName)]
        [InlineData("Create", defraimp_docom.EntityLogicalName)]
        [InlineData("Update", defraimp_docom.EntityLogicalName)]
        public void Execute_WithAReplacingReferenceThatMatches_LinksTheTwoRecordsTheOtherWay(string message, string entityName)
        {
            var target = this.Record(entityName, ReplacingReferenceField, "NEW-1");
            this.ForPostOperation(message, entityName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(entityName, this.Certificate(entityName, "NEW-1", this.foundId));

            this.Execute();

            Assert.Equal(2, this.updates.Count);
            this.AssertUpdate(this.updates[0], entityName, this.targetId, ReplacesField, this.foundId);
            this.AssertUpdate(this.updates[1], entityName, this.foundId, ReplacedByField, this.targetId);
        }

        [Fact]
        public void Execute_WithAReplacedReferenceThatMatches_SetsTheLookupOnTheTargetAndNothingElse()
        {
            var target = (defraimp_itahc)this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1");
            target.defraimp_name = "NEW-1";
            var before = target.Attributes.Keys.ToList();
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName, this.Certificate(defraimp_itahc.EntityLogicalName, "OLD-1", this.foundId));

            this.Execute();

            Assert.Equal(this.foundId, target.defraimp_ReplacedById.Id);
            Assert.Null(target.defraimp_ReplacesId);
            Assert.Equal(
                before.Concat(new[] { ReplacedByField }).OrderBy(key => key, StringComparer.Ordinal),
                target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
        }

        [Fact]
        public void Execute_WithAReplacingReferenceThatMatches_SetsTheLookupOnTheTarget()
        {
            var target = (defraimp_docom)this.Record(defraimp_docom.EntityLogicalName, ReplacingReferenceField, "NEW-1");
            this.ForPostOperation("Update", defraimp_docom.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(defraimp_docom.EntityLogicalName, this.Certificate(defraimp_docom.EntityLogicalName, "NEW-1", this.foundId));

            this.Execute();

            Assert.Equal(this.foundId, target.defraimp_ReplacesId.Id);
            Assert.Null(target.defraimp_ReplacedById);
        }

        [Fact]
        public void Execute_WithBothReferences_ReadsAndWritesTheReplacedOneFirst()
        {
            var olderId = Guid.NewGuid();
            var newerId = Guid.NewGuid();
            var target = this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1");
            target[ReplacingReferenceField] = "NEW-1";
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(
                defraimp_itahc.EntityLogicalName,
                this.Certificate(defraimp_itahc.EntityLogicalName, "OLD-1", olderId),
                this.Certificate(defraimp_itahc.EntityLogicalName, "NEW-1", newerId));

            this.Execute();

            Assert.Equal(
                new[] { "Query", "Update", "Update", "Query", "Update", "Update" },
                this.Runtime.Service.Invocations.Select(invocation => invocation.Method.Name == nameof(IOrganizationService.Update) ? "Update" : "Query").ToArray());
            Assert.Equal(4, this.updates.Count);
            this.AssertUpdate(this.updates[0], defraimp_itahc.EntityLogicalName, this.targetId, ReplacedByField, olderId);
            this.AssertUpdate(this.updates[1], defraimp_itahc.EntityLogicalName, olderId, ReplacesField, this.targetId);
            this.AssertUpdate(this.updates[2], defraimp_itahc.EntityLogicalName, this.targetId, ReplacesField, newerId);
            this.AssertUpdate(this.updates[3], defraimp_itahc.EntityLogicalName, newerId, ReplacedByField, this.targetId);
        }

        [Fact]
        public void Execute_WithBothReferencesAndOnlyTheSecondMatching_LinksOnlyTheSecond()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1");
            target[ReplacingReferenceField] = "NEW-1";
            this.ForPostOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName, this.Certificate(defraimp_itahc.EntityLogicalName, "NEW-1", this.foundId));

            this.Execute();

            this.Runtime.Service.VerifyQueried(defraimp_itahc.EntityLogicalName, Times.Exactly(2));
            Assert.Equal(2, this.updates.Count);
            this.AssertUpdate(this.updates[0], defraimp_itahc.EntityLogicalName, this.targetId, ReplacesField, this.foundId);
            Assert.False(target.Contains(ReplacedByField));
        }

        [Theory]
        [InlineData(ReplacedReferenceField, defraimp_itahc.EntityLogicalName)]
        [InlineData(ReplacingReferenceField, defraimp_itahc.EntityLogicalName)]
        [InlineData(ReplacedReferenceField, defraimp_docom.EntityLogicalName)]
        [InlineData(ReplacingReferenceField, defraimp_docom.EntityLogicalName)]
        public void Execute_WithAReferenceThatMatchesNothing_ReadsOnceAndWritesNothing(string referenceField, string entityName)
        {
            var target = this.Record(entityName, referenceField, "MISSING");
            this.ForPostOperation("Create", entityName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(entityName);

            this.Execute();

            this.Runtime.Service.VerifyQueried(entityName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
            Assert.Empty(this.updates);
            Assert.False(target.Contains(ReplacedByField));
            Assert.False(target.Contains(ReplacesField));
        }

        [Theory]
        [InlineData(defraimp_itahc.EntityLogicalName)]
        [InlineData(defraimp_docom.EntityLogicalName)]
        public void Execute_WithNoReferenceNumbers_ReadsAndWritesNothing(string entityName)
        {
            var target = new Entity(entityName, this.targetId);
            this.ForPostOperation("Update", entityName).WithTarget(target);

            this.Execute();

            this.Runtime.Service.VerifyNoOtherCalls();
            Assert.Equal(new string[0], target.Attributes.Keys.ToArray());
        }

        [Theory]
        [InlineData(ReplacedReferenceField)]
        [InlineData(ReplacingReferenceField)]
        public void Execute_WithAReference_QueriesTheSameTableByNameWithEquality(string referenceField)
        {
            this.ForPostOperation("Create", defraimp_docom.EntityLogicalName).WithTarget(this.Record(defraimp_docom.EntityLogicalName, referenceField, "REF-7"));
            var queries = this.Runtime.Service.ReturnsCertificates(defraimp_docom.EntityLogicalName);

            this.Execute();

            var query = Assert.Single(queries);
            Assert.Equal(defraimp_docom.EntityLogicalName, query.EntityName);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(NameField, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("REF-7", Assert.Single(condition.Values));
        }

        [Fact]
        public void Execute_WithALateBoundTarget_SetsTheLookupOnTheTarget()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.targetId);
            target[ReplacingReferenceField] = "NEW-1";
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName, this.Certificate(defraimp_itahc.EntityLogicalName, "NEW-1", this.foundId));

            this.Execute();

            var lookup = Assert.IsType<EntityReference>(target[ReplacesField]);
            Assert.Equal(this.foundId, lookup.Id);
            Assert.Equal(2, this.updates.Count);
        }

        [Fact]
        public void Execute_WhenTheReadFails_SurfacesTheFailureAndWritesNothing()
        {
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1"));
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>()))
                .Throws(new InvalidOperationException("The read failed."));
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<OrganizationRequest>()))
                .Throws(new InvalidOperationException("The read failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The read failed.", exception.ToString());
            Assert.Empty(this.updates);
        }

        [Fact]
        public void Execute_WhenTheUpdateOfTheTargetFails_SurfacesTheFailureAndDoesNotUpdateTheOtherRecord()
        {
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1"));
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName, this.Certificate(defraimp_itahc.EntityLogicalName, "OLD-1", this.foundId));
            this.Runtime.Service
                .Setup(service => service.Update(It.Is<Entity>(entity => entity.Id == this.targetId)))
                .Throws(new InvalidOperationException("The update failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The update failed.", exception.ToString());
            Assert.Empty(this.updates);
        }

        [Fact]
        public void Execute_WhenTheUpdateOfTheOtherRecordFails_SurfacesTheFailureAfterTheTargetWasUpdated()
        {
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1"));
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName, this.Certificate(defraimp_itahc.EntityLogicalName, "OLD-1", this.foundId));
            this.Runtime.Service
                .Setup(service => service.Update(It.Is<Entity>(entity => entity.Id == this.foundId)))
                .Throws(new InvalidOperationException("The update failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The update failed.", exception.ToString());
            var update = Assert.Single(this.updates);
            Assert.Equal(this.targetId, update.Id);
        }

        // Suspected defects. The tests below pin them so that the migration preserves them; delete them deliberately
        // when the behaviour is decided.
        [Fact]
        public void Execute_WithSeveralMatches_LinksTheFirstOneReturned()
        {
            // Suspected defect: the read is not ordered or limited, so a duplicated name resolves arbitrarily.
            var secondId = Guid.NewGuid();
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1"));
            this.Runtime.Service.ReturnsCertificates(
                defraimp_itahc.EntityLogicalName,
                this.Certificate(defraimp_itahc.EntityLogicalName, "OLD-1", this.foundId),
                this.Certificate(defraimp_itahc.EntityLogicalName, "OLD-1", secondId));

            this.Execute();

            Assert.Equal(2, this.updates.Count);
            Assert.Equal(this.foundId, ((EntityReference)this.updates[0][ReplacedByField]).Id);
            Assert.Equal(this.foundId, this.updates[1].Id);
        }

        [Fact]
        public void Execute_WithANullReferenceNumber_StillQueriesForIt()
        {
            // Suspected defect: only the presence of the attribute is checked, so a cleared reference number is read.
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.targetId);
            target[ReplacedReferenceField] = null;
            this.ForPostOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName);

            this.Execute();

            this.Runtime.Service.VerifyQueried(defraimp_itahc.EntityLogicalName, Times.Once());
            Assert.Empty(this.updates);
        }

        [Fact]
        public void Execute_WithAMatch_BuildsTheLookupsWithoutATableName()
        {
            // Suspected defect: the legacy read projects the match into a new Entity that has only an identifier, so the
            // lookup written to the target is an EntityReference with no logical name. The lookup written to the other
            // record, built from the target, does have one. Whether Dataverse accepts the first has not been observed.
            var target = (defraimp_itahc)this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "OLD-1");
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName, this.Certificate(defraimp_itahc.EntityLogicalName, "OLD-1", this.foundId));

            this.Execute();

            Assert.Null(target.defraimp_ReplacedById.LogicalName);
            Assert.Null(((EntityReference)this.updates[0][ReplacedByField]).LogicalName);
            Assert.Equal(defraimp_itahc.EntityLogicalName, ((EntityReference)this.updates[1][ReplacesField]).LogicalName);
        }

        [Fact]
        public void Execute_WithTheTargetAsTheMatch_LinksTheRecordToItself()
        {
            // Suspected defect: a record whose reference number is its own name is linked to itself.
            this.ForPostOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, ReplacedReferenceField, "SELF"));
            this.Runtime.Service.ReturnsCertificates(defraimp_itahc.EntityLogicalName, this.Certificate(defraimp_itahc.EntityLogicalName, "SELF", this.targetId));

            this.Execute();

            Assert.Equal(2, this.updates.Count);
            Assert.Equal(this.targetId, ((EntityReference)this.updates[0][ReplacedByField]).Id);
            Assert.Equal(this.targetId, ((EntityReference)this.updates[1][ReplacesField]).Id);
        }

        private PluginRuntime ForPostOperation(string message, string entityName)
        {
            return this.Runtime.ForStep(message, entityName, PluginStages.PostOperation, PluginModes.Synchronous);
        }

        private Entity Record(string entityName, string referenceField, string reference)
        {
            Entity record = entityName == defraimp_docom.EntityLogicalName
                ? new defraimp_docom { Id = this.targetId }
                : (Entity)new defraimp_itahc { Id = this.targetId };
            record[referenceField] = reference;
            return record;
        }

        private Entity Certificate(string entityName, string name, Guid id)
        {
            Entity record = entityName == defraimp_docom.EntityLogicalName
                ? new defraimp_docom { Id = id }
                : (Entity)new defraimp_itahc { Id = id };
            record[NameField] = name;
            return record;
        }

        private void AssertUpdate(Entity update, string entityName, Guid id, string lookupField, Guid lookupId)
        {
            Assert.Equal(entityName, update.LogicalName);
            Assert.Equal(id, update.Id);
            Assert.Equal(new[] { lookupField }, update.Attributes.Keys.ToArray());
            var lookup = Assert.IsType<EntityReference>(update[lookupField]);
            Assert.Equal(lookupId, lookup.Id);
        }
    }

    // Test-local set-up: answers each read of the table with the records whose name is the one asked for, or with
    // nothing, and answers a legacy RetrieveMultiple and an early-bound LINQ Execute alike.
    internal static class CertificateServiceExtensions
    {
        public static IList<QueryExpression> ReturnsCertificates(this Mock<IOrganizationService> service, string logicalName, params Entity[] certificates)
        {
            var queries = new List<QueryExpression>();

            EntityCollection Answer(QueryExpression query)
            {
                queries.Add(query);
                var name = (string)query.GetAllConditions().Single().Values.FirstOrDefault();
                return new EntityCollection(certificates.Where(certificate => certificate.GetAttributeValue<string>("defraimp_name") == name).ToList())
                {
                    EntityName = logicalName,
                };
            }

            service
                .Setup(value => value.Execute(It.Is<OrganizationRequest>(request => IsFor(request, logicalName))))
                .Returns<OrganizationRequest>(request => new RetrieveMultipleResponse
                {
                    Results = new ParameterCollection { { "EntityCollection", Answer((QueryExpression)((RetrieveMultipleRequest)request).Query) } },
                });
            service
                .Setup(value => value.RetrieveMultiple(It.Is<QueryBase>(query => IsFor(query, logicalName))))
                .Returns<QueryBase>(query => Answer((QueryExpression)query));
            return queries;
        }

        private static bool IsFor(OrganizationRequest request, string logicalName)
        {
            return request is RetrieveMultipleRequest retrieve && IsFor(retrieve.Query, logicalName);
        }

        private static bool IsFor(QueryBase query, string logicalName)
        {
            return query is QueryExpression expression && expression.EntityName == logicalName;
        }
    }
}
