namespace Defra.Imports.UnitTests.Application.ImporterNotifications
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Application.ImporterNotifications;
    using Defra.Imports.Application.ImporterNotifications.Messages;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Moq;
    using Xunit;

    public sealed class ImporterNotificationComplementWriterTests
    {
        private const string LogTag = "ProcessINSASBMessage";

        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly Mock<ILogWriter> logger = new Mock<ILogWriter>();
        private readonly ImporterNotificationComplementWriter writer;

        public ImporterNotificationComplementWriterTests()
        {
            this.writer = new ImporterNotificationComplementWriter(
                this.service.Object,
                new ImporterNotificationMessageQueries(this.service.Object),
                this.logger.Object);
        }

        [Fact]
        public void Constructor_NullArgument_ThrowsArgumentNullException()
        {
            var queries = new ImporterNotificationMessageQueries(this.service.Object);

            Assert.Throws<ArgumentNullException>(() => new ImporterNotificationComplementWriter(null, queries, this.logger.Object));
            Assert.Throws<ArgumentNullException>(() => new ImporterNotificationComplementWriter(this.service.Object, null, this.logger.Object));
            Assert.Throws<ArgumentNullException>(() => new ImporterNotificationComplementWriter(this.service.Object, queries, null));
        }

        [Fact]
        public void Attach_TradeLineItems_AddsOneCollectionOfComplementsWithoutALookup()
        {
            var notification = new defraimp_ImporterNotification { Id = Guid.NewGuid() };

            this.writer.Attach(notification, new[] { Item(Line("Canis lupus"), null, Line("Felis catus")), null, Item(Line("Bos taurus")) });

            var related = Assert.Single(notification.RelatedEntities);
            Assert.Equal(
                defraimp_commoditycomplement.Fields.defraimp_importernotification_defraimp_commoditycomplement_ImporterNotification,
                related.Key.SchemaName);
            var complements = related.Value.Entities.Cast<defraimp_commoditycomplement>().ToList();
            Assert.Equal(new[] { "Canis lupus", "Felis catus", "Bos taurus" }, complements.Select(c => c.defraimp_name));
            Assert.All(complements, complement => Assert.Null(complement.defraimp_ImporterNotificationId));
            this.service.Verify(o => o.Execute(It.IsAny<OrganizationRequest>()), Times.Never);
        }

        [Fact]
        public void Attach_NoTradeLineItems_AttachesNothing()
        {
            var notification = new defraimp_ImporterNotification { Id = Guid.NewGuid() };

            this.writer.Attach(notification, new[] { null, Item(), Item(null, null) });
            this.writer.Attach(notification, null);
            this.writer.Attach(notification, new IncludedConsignmentItem[0]);

            Assert.Empty(notification.RelatedEntities);
        }

        [Fact]
        public void Attach_LineItemWithoutOptionalData_LogsEachMissingValueAtInfo()
        {
            this.writer.Attach(new defraimp_ImporterNotification(), new[] { Item(Line("Loris tardigradus")) });

            foreach (var text in new[]
            {
                "No number of animals identified",
                "Could not format string number of animals",
                "Could not find value for number of packages",
                "Could not find commodity ID",
                "Could not find commodity description",
            })
            {
                this.logger.Verify(o => o.Log(Severity.Info, LogTag, text), Times.Once);
            }
        }

        [Fact]
        public void Create_ConsignmentItems_SendsOneBatchForEachItemThatHasComplementsEachLookingUpTheNotification()
        {
            var batches = new List<ExecuteMultipleRequest>();
            this.service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(request => batches.Add((ExecuteMultipleRequest)request))
                .Returns(new ExecuteMultipleResponse());
            var notification = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());

            this.writer.Create(notification, new[] { null, Item(), Item(Line("Canis lupus"), null, Line("Felis catus")), Item(Line("Bos taurus")) });

            Assert.Equal(2, batches.Count);
            Assert.All(batches, batch =>
            {
                Assert.True(batch.Settings.ContinueOnError);
                Assert.True(batch.Settings.ReturnResponses);
            });
            var complements = batches.SelectMany(batch => batch.Requests).Cast<CreateRequest>().Select(r => (defraimp_commoditycomplement)r.Target).ToList();
            Assert.Equal(new[] { "Canis lupus", "Felis catus", "Bos taurus" }, complements.Select(c => c.defraimp_name));
            Assert.All(complements, complement => Assert.Equal(notification, complement.defraimp_ImporterNotificationId));
        }

        [Fact]
        public void Create_NoConsignmentItems_SendsNothing()
        {
            this.writer.Create(new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid()), null);
            this.writer.Create(new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid()), new IncludedConsignmentItem[0]);

            this.service.Verify(o => o.Execute(It.IsAny<OrganizationRequest>()), Times.Never);
        }

        [Fact]
        public void DeleteExisting_Complements_DeletesThemInOneBatchThatReturnsItsResponses()
        {
            var first = new defraimp_commoditycomplement { Id = Guid.NewGuid() };
            var second = new defraimp_commoditycomplement { Id = Guid.NewGuid() };
            this.service.ReturnsRecords(defraimp_commoditycomplement.EntityLogicalName, first, second);
            ExecuteMultipleRequest sent = null;
            this.service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(request => sent = (ExecuteMultipleRequest)request)
                .Returns(new ExecuteMultipleResponse());

            this.writer.DeleteExisting(new defraimp_ImporterNotification { Id = Guid.NewGuid() });

            Assert.True(sent.Settings.ContinueOnError);
            Assert.True(sent.Settings.ReturnResponses);
            Assert.Equal(new[] { first.Id, second.Id }, sent.Requests.Cast<DeleteRequest>().Select(r => r.Target.Id));
        }

        [Fact]
        public void DeleteExisting_NoComplements_SendsNothing()
        {
            this.service.ReturnsRecords(defraimp_commoditycomplement.EntityLogicalName);

            this.writer.DeleteExisting(new defraimp_ImporterNotification { Id = Guid.NewGuid() });

            this.service.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        [Fact]
        public void Create_FaultedBatch_LogsAnErrorWithTheMessagesOfTheFaultedResponsesOnly()
        {
            var responses = new ExecuteMultipleResponseItemCollection
            {
                new ExecuteMultipleResponseItem { Fault = new OrganizationServiceFault { Message = "First failure" } },
                new ExecuteMultipleResponseItem(),
                new ExecuteMultipleResponseItem { Fault = new OrganizationServiceFault { Message = "Second failure" } },
            };
            this.service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Returns(new ExecuteMultipleResponse
                {
                    Results = new ParameterCollection { { "IsFaulted", true }, { "Responses", responses } },
                });

            this.writer.Create(new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid()), new[] { Item(Line("Canis lupus")) });

            this.logger.Verify(o => o.Log(Severity.Error, LogTag, "ExecuteMultiple completed with fault First failure, Second failure"), Times.Once);
        }

        [Fact]
        public void Create_BatchWithoutFault_LogsNoError()
        {
            this.service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Returns(new ExecuteMultipleResponse());

            this.writer.Create(new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid()), new[] { Item(Line("Canis lupus")) });

            this.logger.Verify(o => o.Log(Severity.Error, It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        // A consignment item with the given trade line items, any of which may be null; with none it has no array.
        private static IncludedConsignmentItem Item(params IncludedTradeLineItem[] lineItems)
        {
            var json = lineItems.Length == 0
                ? "{}"
                : "{ \"includedTradeLineItem\": [" + string.Join(",", lineItems.Select(Json)) + "] }";
            return InsMessageSerializer.Deserialize<IncludedConsignmentItem>(json);
        }

        private static IncludedTradeLineItem Line(string scientificName)
        {
            return InsMessageSerializer.Deserialize<IncludedTradeLineItem>("{ \"scientificName\": \"" + scientificName + "\" }");
        }

        private static string Json(IncludedTradeLineItem lineItem)
        {
            return lineItem == null ? "null" : "{ \"scientificName\": \"" + lineItem.ScientificName + "\" }";
        }
    }
}
