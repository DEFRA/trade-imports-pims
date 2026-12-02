namespace Defra.Imports.UnitTests.Workflows.ImporterNotification
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.ImporterNotification;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // The entry point of the importer notification upsert. These tests drive the real activity through
    // WorkflowInvoker against a strict simulated service, so every read and write the activity makes is declared by
    // the test. They were written against the legacy ProcessINSASBMessage, and they are the proof that the migration
    // preserved behaviour. Messages are JSON, as the INS portal sends them. The trace output is asserted because the
    // legacy code reported its decisions only through the tracing service.
    public sealed class UpsertImporterNotificationActivityTests : WorkflowActivityTestBase<UpsertImporterNotification>
    {
        private const string MessageInput = "ASBMessage";
        private const string ResponseOutput = "Response";
        private const string MessageOutput = "Message";
        private const string CategoryOutput = "Category";

        public UpsertImporterNotificationActivityTests()
        {
            // Default: no existing notification, no countries and no existing commodity complements.
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);
            this.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.Service.ReturnsRecords(defraimp_commoditycomplement.EntityLogicalName);

            // Default: updates, and batches of complement creates and deletes, are accepted.
            this.Service.Setup(o => o.Update(It.IsAny<Entity>()));
            this.Service.Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>())).Returns(new ExecuteMultipleResponse());
        }

        private Mock<IOrganizationService> Service => this.Runtime.Service;

        // ── Argument contract ─────────────────────────────────────────────────

        [Fact]
        public void Activity_Input_HasItsRegisteredNameTypeAndRequirement()
        {
            var property = typeof(UpsertImporterNotification).GetProperty(MessageInput);

            Assert.Equal(typeof(InArgument<string>), property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(MessageInput, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Null(property.GetCustomAttribute<ReferenceTargetAttribute>());
        }

        [Theory]
        [InlineData(ResponseOutput, typeof(OutArgument<bool>))]
        [InlineData(MessageOutput, typeof(OutArgument<string>))]
        [InlineData(CategoryOutput, typeof(OutArgument<string>))]
        public void Activity_Output_HasItsRegisteredNameTypeAndRequirement(string name, Type type)
        {
            var property = typeof(UpsertImporterNotification).GetProperty(name);

            Assert.Equal(type, property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(name, property.GetCustomAttribute<OutputAttribute>().Name);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheInputAndTheThreeOutputs()
        {
            var arguments = typeof(UpsertImporterNotification)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { MessageInput, CategoryOutput, MessageOutput, ResponseOutput },
                arguments.OrderBy(name => name, StringComparer.Ordinal));
        }

        [Fact]
        public void Invoke_InputLeftOut_FailsAndCallsNothing()
        {
            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(new Dictionary<string, object>());
        }

        [Fact]
        public void Invoke_ValidMessage_UsesTheServiceOfTheExecutingUser()
        {
            this.Service.Setup(o => o.Create(It.IsAny<Entity>())).Returns(Guid.NewGuid());

            this.Upsert(BuildMessage("INS-UID", 1, "SUBMITTED"));

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        // ── Outputs and trace ─────────────────────────────────────────────────

        [Fact]
        public void Invoke_Created_TracesTheProcessingAndTheResponse()
        {
            this.Service.Setup(o => o.Create(It.IsAny<Entity>())).Returns(Guid.NewGuid());

            this.Upsert(BuildMessage("INS-TRACE", 1, "SUBMITTED"));

            Assert.Equal(
                new[]
                {
                    "ProcessINSASBMessage: Info: Importer Notification with Name: INS-TRACE created successfully.",
                    "UpsertImporterNotification: Info: Response: True, Category: success, Message: Importer Notification with Name: INS-TRACE created successfully.",
                },
                this.Runtime.Tracing.Messages);
        }

        [Fact]
        public void Invoke_NoUpdateNeeded_TracesTheProcessingAndTheResponse()
        {
            this.Service.ReturnsRecords(
                defraimp_ImporterNotification.EntityLogicalName,
                new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_AggregateVersion = 3 });

            this.Upsert(BuildMessage("INS-TRACE2", 3, "SUBMITTED"));

            Assert.Equal(
                new[]
                {
                    "ProcessINSASBMessage: Info: No update needed for Importer Notification with Name: INS-TRACE2. Existing version: 3, Incoming version: 3",
                    "UpsertImporterNotification: Info: Response: False, Category: noUpdate, Message: No update needed for Importer Notification with Name: INS-TRACE2. Existing version: 3, Incoming version: 3",
                },
                this.Runtime.Tracing.Messages);
        }

        [Fact]
        public void Invoke_WhenTheProcessorFailsToReport_TheActivityReportsTheErrorItself()
        {
            // Tracing fails for the processor's error line, so the failure escapes the processor and reaches the
            // activity's own catch.
            this.Runtime.Tracing.ThrowWhenMessageStartsWith("ProcessINSASBMessage: Error");

            var outputs = this.Invoke(MessageInput, null);

            Assert.False((bool)outputs[ResponseOutput]);
            Assert.Equal("error", (string)outputs[CategoryOutput]);
            Assert.Equal("Error processing ASB message: Tracing failed.", (string)outputs[MessageOutput]);
            Assert.Contains(this.Runtime.Tracing.Messages, message => message == "UpsertImporterNotification: Error: Error processing ASB message: Tracing failed.");
        }

        // ── Query shapes ──────────────────────────────────────────────────────

        [Fact]
        public void Invoke_LooksUpTheNotificationByNameAskingForThreeColumns()
        {
            var queries = this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Upsert(BuildMessage("INS-Q1", 1, "DRAFT"));

            var query = Assert.Single(queries);
            var condition = Assert.Single(query.Criteria.Conditions);
            Assert.Equal(defraimp_ImporterNotification.Fields.defraimp_Name, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("INS-Q1", Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Equal(
                new[]
                {
                    defraimp_ImporterNotification.Fields.defraimp_Name,
                    defraimp_ImporterNotification.Fields.defraimp_AggregateVersion,
                    defraimp_ImporterNotification.Fields.defraimp_lastupdated,
                },
                query.ColumnSet.Columns);
        }

        [Fact]
        public void Invoke_LooksUpEachDistinctCountryCodeOnceWithAnOrFilter()
        {
            var queries = this.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.Service.Setup(o => o.Create(It.IsAny<Entity>())).Returns(Guid.NewGuid());

            // The issuer and the consignee share a country, whose code differs only in case.
            this.Upsert(BuildMessageWithTwoCountries("INS-Q2", "GB", "gb", "FR"));

            var query = Assert.Single(queries);
            Assert.Equal(LogicalOperator.Or, query.Criteria.FilterOperator);
            Assert.Equal(2, query.Criteria.Conditions.Count);
            Assert.All(query.Criteria.Conditions, condition =>
            {
                Assert.Equal(defra_country.Fields.defra_isocodealpha2, condition.AttributeName);
                Assert.Equal(ConditionOperator.Equal, condition.Operator);
            });
            Assert.Equal(
                new[] { "FR", "GB" },
                query.Criteria.Conditions.Select(condition => ((string)condition.Values.Single()).ToUpperInvariant()).OrderBy(code => code, StringComparer.Ordinal));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Equal(
                new[]
                {
                    defra_country.Fields.defra_countryId,
                    defra_country.Fields.defra_isocodealpha2,
                    defra_country.Fields.defra_name,
                },
                query.ColumnSet.Columns);
        }

        // ── Order and shape of the writes ─────────────────────────────────────

        [Fact]
        public void Invoke_Create_CreatesTheNotificationThenItsComplementsInOneExecuteMultiple()
        {
            var calls = new List<string>();
            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(entity => calls.Add("Create " + entity.LogicalName))
                .Returns(Guid.NewGuid());
            ExecuteMultipleRequest sent = null;
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(request =>
                {
                    calls.Add("ExecuteMultiple");
                    sent = (ExecuteMultipleRequest)request;
                })
                .Returns(new ExecuteMultipleResponse());

            this.Upsert(this.BuildMessageWithIncludedTradeLineItems("INS-W1", 1, "SUBMITTED"));

            Assert.Equal(new[] { "Create defraimp_importernotification", "ExecuteMultiple" }, calls);
            Assert.True(sent.Settings.ContinueOnError);
            Assert.False(sent.Settings.ReturnResponses);
            Assert.Equal(2, sent.Requests.Count);
            Assert.All(sent.Requests, request => Assert.IsType<CreateRequest>(request));
        }

        [Fact]
        public void Invoke_Update_UpdatesThenDeletesTheOldComplementsThenCreatesTheNewOnes()
        {
            var calls = new List<string>();
            var existingId = Guid.NewGuid();
            this.Service.ReturnsRecords(
                defraimp_ImporterNotification.EntityLogicalName,
                new defraimp_ImporterNotification { Id = existingId, defraimp_Name = "INS-W2", defraimp_AggregateVersion = 1 });
            var complementQueries = this.Service.ReturnsRecords(
                defraimp_commoditycomplement.EntityLogicalName,
                new defraimp_commoditycomplement { Id = Guid.NewGuid() });
            this.Service
                .Setup(o => o.Update(It.IsAny<Entity>()))
                .Callback<Entity>(entity => calls.Add("Update " + entity.LogicalName));
            var batches = new List<ExecuteMultipleRequest>();
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(request =>
                {
                    var batch = (ExecuteMultipleRequest)request;
                    batches.Add(batch);
                    calls.Add("ExecuteMultiple " + batch.Requests[0].GetType().Name);
                })
                .Returns(new ExecuteMultipleResponse());

            this.Upsert(this.BuildMessageWithIncludedTradeLineItems("INS-W2", 2, "SUBMITTED"));

            Assert.Equal(
                new[] { "Update defraimp_importernotification", "ExecuteMultiple DeleteRequest", "ExecuteMultiple CreateRequest" },
                calls);
            Assert.All(batches, batch =>
            {
                Assert.True(batch.Settings.ContinueOnError);
                Assert.False(batch.Settings.ReturnResponses);
            });

            var query = Assert.Single(complementQueries);
            var condition = Assert.Single(query.Criteria.Conditions);
            Assert.Equal(defraimp_commoditycomplement.Fields.defraimp_ImporterNotificationId, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(existingId, Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Empty(query.ColumnSet.Columns);
        }

        [Fact]
        public void Invoke_ExistingNotificationWithANewerVersionAndDraftStatus_StillUpdates()
        {
            // The draft check applies only when creating: an existing record is updated with a draft message.
            this.Service.ReturnsRecords(
                defraimp_ImporterNotification.EntityLogicalName,
                new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_AggregateVersion = 1 });
            defraimp_ImporterNotification updated = null;
            this.Service
                .Setup(o => o.Update(It.IsAny<Entity>()))
                .Callback<Entity>(entity => updated = (defraimp_ImporterNotification)entity);

            var result = this.Upsert(BuildMessage("INS-W3", 2, "DRAFT"));

            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Equal(defraimp_importernotificationstatus.Draft, updated.defraimp_status);
        }

        [Fact]
        public void Invoke_ExistingNotificationWithNeitherVersionNorLastUpdated_IsNeverUpdatedByDate()
        {
            // Suspected defect: the date comparison is lifted over a null last-updated value, so it is false and
            // such a record is never updated, however recent the incoming status change.
            this.Service.ReturnsRecords(
                defraimp_ImporterNotification.EntityLogicalName,
                new defraimp_ImporterNotification { Id = Guid.NewGuid() });

            var result = this.Upsert(BuildMessageWithStatusChanges("INS-W4", 1, "SUBMITTED", "2030-01-01 08:00:00"));

            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("based on last updated date", result.Item3);
        }

        // ── Suspected defects ─────────────────────────────────────────────────

        [Fact]
        public void Invoke_PostalAddressWithoutACountryId_FailsTheWholeMessage()
        {
            // Suspected defect: the country dictionary is read with a null key, which throws, so a party whose
            // address has no countryId rejects the message with an error response instead of leaving the country
            // unset.
            var message = BuildMessageWithIssuer("INS-D1", 1, "SUBMITTED", "Co", "1 St", null, "City", "AA1 1AA", null, null, null, null);

            var result = this.Upsert(message);

            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.StartsWith("Error processing Importer Notification:", result.Item3, StringComparison.Ordinal);
            this.Service.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
        }

        [Fact]
        public void Invoke_StatusChangeDatesAreOrderedAsText_NotAsDates()
        {
            // Suspected defect: status changes are ordered by their date text, so day-first dates sort wrongly. The
            // earliest submission here is 10 January, but "09/02/2024" sorts before "10/01/2024".
            var message = @"{
              ""aggregateVersion"": 1,
              ""data"": { ""exchangedDocument"": { ""identifier"": ""INS-D2"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 } },
              ""statusChanges"": [
                { ""status"": ""SUBMITTED"", ""dateChanged"": ""10/01/2024"" },
                { ""status"": ""SUBMITTED"", ""dateChanged"": ""09/02/2024"" }
              ]
            }";

            var created = this.CaptureCreatedEntity(message);

            Assert.Equal(new DateTime(2024, 2, 9), created.defraimp_submissiondate);
        }

        // ── Messages and outcomes ─────────────────────────────────────────────

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when given invalid JSON.
        /// </summary>
        [Fact]
        [Trait("Category", "Deserialization")]
        public void UpsertImporterNotification_WithInvalidJson_ReturnsFalseAndLogsError()
        {
            // Act
            var result = this.Upsert("not valid json {{{{");

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("Error deserializing message", result.Item3);

            this.AssertTracedOnce(Severity.Error, "Error deserializing message");
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when the message is null.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithNullMessage_ReturnsFalseAndLogsError()
        {
            // Act
            var result = this.Upsert(null);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("service bus message is null or empty", result.Item3);

            this.AssertTracedOnce(Severity.Error, "service bus message is null or empty");
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when the message is whitespace.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithWhitespaceMessage_ReturnsFalseAndLogsError()
        {
            // Act
            var result = this.Upsert("   ");

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("service bus message is null or empty", result.Item3);

            this.AssertTracedOnce(Severity.Error, "service bus message is null or empty");
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when the message has no identifier.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithMissingIdentifier_ReturnsFalseAndLogsError()
        {
            // Arrange
            var message = @"{ ""aggregateVersion"": 1, ""data"": { ""exchangedDocument"": {} } }";

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("data.exchangedDocument.identifier", result.Item3);

            this.AssertTracedOnce(Severity.Error, "data.exchangedDocument.identifier");
        }

        /// <summary>
        /// Tests that UpsertImporterNotification creates a new record when no existing record is found and the status is SUBMITTED.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenNoExistingRecordAndStatusSubmitted_CreatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessage("INS-001", 1, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("INS-001", result.Item3);
            Assert.Contains("created successfully", result.Item3);

            this.Service.Verify(
                o => o.Create(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);

            this.Service.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification creates a new record when no existing record is found and the status is AMEND.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenNoExistingRecordAndStatusAmend_CreatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessage("INS-002", 1, "AMEND");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("created successfully", result.Item3);

            this.Service.Verify(
                o => o.Create(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification does not create a new record when no existing record is found and the status is DRAFT, and returns false with a draft message.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenNoExistingRecordAndStatusDraft_DoesNotCreateAndReturnsFalseWithDraftMessage()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            var message = BuildMessage("INS-003", 1, "DRAFT");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("draft", result.Item2);
            Assert.Contains("Draft status", result.Item3);

            this.Service.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
            this.Service.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification creates a new record when no existing record is found and the status is DELETED.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenNoExistingRecordAndStatusDeleted_CreatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessage("INS-004", 1, "DELETED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("created successfully", result.Item3);

            this.Service.Verify(
                o => o.Create(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when the notification status code is unsupported.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenUnsupportedStatusCode_ReturnsFalseAndLogsError()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            var message = BuildMessage("INS-005", 1, "UNKNOWN_STATUS");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("Error processing Importer Notification", result.Item3);

            this.AssertTracedOnce(Severity.Error, "Error processing Importer Notification");
        }

        /// <summary>
        /// Tests that UpsertImporterNotification updates an existing record when the incoming version is higher than the existing version, and returns true with a success message.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenExistingRecordWithLowerVersion_UpdatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "INS-010",
                defraimp_AggregateVersion = 1,
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingRecord);

            var message = BuildMessage("INS-010", 2, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("INS-010", result.Item3);
            Assert.Contains("updated successfully", result.Item3);

            this.Service.Verify(
                o => o.Update(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);

            this.Service.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification does not update an existing record when the incoming version is equal to the existing version, and returns false with a no update message.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenExistingRecordWithEqualVersion_DoesNotUpdateAndReturnsFalseWithNoUpdateMessage()
        {
            // Arrange
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "INS-011",
                defraimp_AggregateVersion = 3,
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingRecord);

            var message = BuildMessage("INS-011", 3, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);
            Assert.Contains("INS-011", result.Item3);

            this.Service.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.Service.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification does not update an existing record when the incoming version is lower than the existing version, and returns false with a no update message.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenExistingRecordWithHigherVersion_DoesNotUpdateAndReturnsFalseWithNoUpdateMessage()
        {
            // Arrange
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "INS-012",
                defraimp_AggregateVersion = 5,
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingRecord);

            var message = BuildMessage("INS-012", 4, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);

            this.Service.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.Service.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification updates an existing record with no aggregate version when the incoming status change date is newer than the existing last updated date.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenExistingRecordHasNoAggregateVersionAndIncomingDateIsNewer_UpdatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "INS-020",
                defraimp_lastupdated = new DateTime(2024, 1, 1, 10, 0, 0),
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingRecord);

            var message = BuildMessageWithStatusChanges("INS-020", 1, "SUBMITTED", "2024-06-01 12:00:00");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("INS-020", result.Item3);
            Assert.Contains("updated successfully", result.Item3);

            this.Service.Verify(
                o => o.Update(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification does not update an existing record with no aggregate version when the incoming status change date is older than the existing last updated date.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenExistingRecordHasNoAggregateVersionAndIncomingDateIsOlder_DoesNotUpdateAndReturnsFalseWithNoUpdateMessage()
        {
            // Arrange
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "INS-021",
                defraimp_lastupdated = new DateTime(2025, 1, 1, 10, 0, 0),
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingRecord);

            var message = BuildMessageWithStatusChanges("INS-021", 1, "SUBMITTED", "2024-01-01 08:00:00");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);
            Assert.Contains("last updated date", result.Item3);

            this.Service.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.Service.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification does not update an existing record with no aggregate version when there are no status changes in the incoming message.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenExistingRecordHasNoAggregateVersionAndNoStatusChanges_DoesNotUpdateAndReturnsFalseWithNoUpdateMessage()
        {
            // Arrange
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "INS-022",
                defraimp_lastupdated = new DateTime(2024, 1, 1, 10, 0, 0),
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingRecord);

            var message = BuildMessage("INS-022", 1, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);
            Assert.Contains("no status change found", result.Item3);

            this.Service.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.Service.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when the organization service throws an exception during retrieval.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenOrgServiceThrowsOnRetrieve_ReturnsFalseAndLogsError()
        {
            // Arrange
            this.ThrowsOnQuery(defraimp_ImporterNotification.EntityLogicalName, new InvalidOperationException("CRM unavailable"));

            var message = BuildMessage("INS-099", 1, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("Error processing Importer Notification", result.Item3);

            this.AssertTracedOnce(Severity.Error, "Error processing Importer Notification");
        }

        // ── Person responsible address (formatting) ───────────────────────────

        [Fact]
        public void PersonResponsibleAddress_WithAllParts_IsASingleCommaDelimitedString()
        {
            var message = BuildMessageWithIssuer("INS-230", 1, "SUBMITTED", "Co", "1 High Street", "Flat 2", "London", "SW1A 1AA", null, null, null, "GB");

            var created = this.CaptureCreatedEntity(message);

            Assert.Equal("1 High Street, Flat 2, London, SW1A 1AA", created.defraimp_personresponsibleaddress);
        }

        [Fact]
        public void PersonResponsibleAddress_WithNullAndEmptyParts_ExcludesBlankParts()
        {
            var message = BuildMessageWithIssuer("INS-231", 1, "SUBMITTED", "Co", "1 High Street", string.Empty, "London", null, null, null, null, "GB");

            var created = this.CaptureCreatedEntity(message);

            Assert.Equal("1 High Street, London", created.defraimp_personresponsibleaddress);
        }

        [Fact]
        public void PersonResponsibleAddress_WithAllNullParts_IsAnEmptyString()
        {
            var message = BuildMessageWithIssuer("INS-232", 1, "SUBMITTED", "Co", null, null, null, null, null, null, null, "GB");

            var created = this.CaptureCreatedEntity(message);

            Assert.Equal(string.Empty, created.defraimp_personresponsibleaddress);
        }

        // ── Place of destination is the permanent address (address comparison) ─

        [Fact]
        public void PermanentAddressFlag_BothAddressesMissing_IsTrue()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithDestination("INS-240", null, "{}"));

            Assert.True(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        [Fact]
        public void PermanentAddressFlag_DestinationAddressMissingPermanentAddressPresent_IsFalse()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithDestination("INS-241", null, PostalAddressJson("1 High Street", null, "London", "SW1A 1AA", "GB")));

            Assert.False(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        [Fact]
        public void PermanentAddressFlag_DestinationAddressPresentPermanentAddressMissing_IsFalse()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithDestination("INS-242", PostalAddressJson("1 High Street", null, "London", "SW1A 1AA", "GB"), "{}"));

            Assert.False(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        [Fact]
        public void PermanentAddressFlag_IdenticalAddresses_IsTrue()
        {
            var address = PostalAddressJson("1 High Street", "Flat 2", "London", "SW1A 1AA", "GB");

            var created = this.CaptureCreatedEntity(BuildMessageWithDestination("INS-243", address, address));

            Assert.True(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        [Fact]
        public void PermanentAddressFlag_AddressesWithDifferentPostcode_IsFalse()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithDestination(
                "INS-244",
                PostalAddressJson("1 High Street", null, "London", "SW1A 1AA", "GB"),
                PostalAddressJson("1 High Street", null, "London", "EC1A 1BB", "GB")));

            Assert.False(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        [Fact]
        public void PermanentAddressFlag_AddressesWithDifferentCountry_IsFalse()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithDestination(
                "INS-245",
                PostalAddressJson("1 High Street", null, "London", "SW1A 1AA", "GB"),
                PostalAddressJson("1 High Street", null, "London", "SW1A 1AA", "FR")));

            Assert.False(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        [Fact]
        public void PermanentAddressFlag_IdenticalAddressesDifferentCasing_IsTrue()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithDestination(
                "INS-246",
                PostalAddressJson("1 high street", null, "LONDON", "sw1a 1aa", "gb"),
                PostalAddressJson("1 HIGH STREET", null, "london", "SW1A 1AA", "GB")));

            Assert.True(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        // ── Country lookup ────────────────────────────────────────────────────

        [Fact]
        public void Countries_WithNoCountryCodes_AreNotQueried()
        {
            this.Service.Setup(o => o.Create(It.IsAny<Entity>())).Returns(Guid.NewGuid());

            this.Upsert(BuildMessage("INS-100", 1, "SUBMITTED"));

            this.Service.VerifyQueried(defra_country.EntityLogicalName, Times.Never());
        }

        [Fact]
        public void Countries_WithCountryCodes_AreQueriedOnceAndResolveTheReference()
        {
            var gbCountry = new defra_country { Id = Guid.NewGuid(), defra_isocodealpha2 = "GB" };
            var queries = this.Service.ReturnsRecords(defra_country.EntityLogicalName, gbCountry);

            var created = this.CaptureCreatedEntity(BuildMessageWithIssuer("INS-101", 1, "SUBMITTED", "Test Co", "1 St", null, "City", "AA1 1AA", null, null, null, "GB"));

            var query = Assert.Single(queries);
            Assert.True(query.Criteria.Conditions.Count > 0);
            Assert.Equal(gbCountry.Id, created.defraimp_PersonResponsibleCountryId.Id);
        }

        [Fact]
        public void Countries_MissingFromDataverse_AreTracedAsAWarning()
        {
            this.Service.Setup(o => o.Create(It.IsAny<Entity>())).Returns(Guid.NewGuid());

            this.Upsert(BuildMessageWithIssuer("INS-102", 1, "SUBMITTED", "Test Co", "1 St", null, "City", "AA1 1AA", null, null, null, "ZZ"));

            this.AssertTracedOnce(Severity.Warning, "ZZ");
            Assert.Contains(this.Runtime.Tracing.Messages, message => message == "ProcessINSASBMessage: Warning: Country with ISO code 'ZZ' not found in Dataverse.");
        }

        // ── ApplyIssuerDetails ────────────────────────────────────────────────

        /// <summary>
        /// Tests that ApplyIssuerDetails maps company name, formatted address, and contact details
        /// onto the notification when an issuer with a postal address and contact is present.
        /// </summary>
        [Fact]
        public void ApplyIssuerDetails_WithFullIssuer_MapsAllFieldsCorrectly()
        {
            // Arrange
            var message = BuildMessageWithIssuer(
                "INS-200",
                1,
                "SUBMITTED",
                issuerName: "Responsible Co",
                line1: "10 Test St",
                line2: "Floor 2",
                city: "London",
                postcode: "SW1A 1AA",
                country: "GB",
                personName: "Jane Doe",
                email: "jane@example.com",
                phone: "01234 567890");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("Responsible Co", created.defraimp_personresponsiblecompanyname);
            Assert.Equal("10 Test St, Floor 2, London, SW1A 1AA", created.defraimp_personresponsibleaddress);
            Assert.Equal("Jane Doe", created.defraimp_personresponsiblename);
            Assert.Equal("jane@example.com", created.defraimp_personresponsibleemail);
            Assert.Equal("01234 567890", created.defraimp_personresponsiblephone);
        }

        /// <summary>
        /// Tests that ApplyIssuerDetails does not set any person-responsible fields when the issuer is null.
        /// </summary>
        [Fact]
        public void ApplyIssuerDetails_WithNullIssuer_DoesNotSetAnyFields()
        {
            // Arrange — message has no issuer
            var created = this.CaptureCreatedEntity(BuildMessage("INS-201", 1, "SUBMITTED"));

            // Assert
            Assert.Null(created.defraimp_personresponsiblecompanyname);
            Assert.Null(created.defraimp_personresponsiblename);
            Assert.Null(created.defraimp_personresponsibleemail);
        }

        // ── ApplyOriginDetails ────────────────────────────────────────────────

        /// <summary>
        /// Tests that ApplyOriginDetails sets the region of origin from subordinate country subdivision.
        /// </summary>
        [Fact]
        public void ApplyOriginDetails_WithOriginCountryAndSubDivision_SetsRegionOfOrigin()
        {
            // Arrange
            var message = BuildMessageWithOriginCountry("INS-210", 1, "SUBMITTED", countryCode: "FR", regionIdentifier: "BRE");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("BRE", created.defraimp_commoditiesregionoforigin);
        }

        /// <summary>
        /// Tests that ApplyOriginDetails does not set region of origin when no subdivision is present.
        /// </summary>
        [Fact]
        public void ApplyOriginDetails_WithNoSubDivision_DoesNotSetRegionOfOrigin()
        {
            // Arrange
            var message = BuildMessageWithOriginCountry("INS-211", 1, "SUBMITTED", countryCode: "FR", regionIdentifier: null);
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_commoditiesregionoforigin);
        }

        // ── ApplyConsigneeDetails ─────────────────────────────────────────────

        /// <summary>
        /// Tests that ApplyConsigneeDetails maps all consignee fields when a full consignee party is present.
        /// </summary>
        [Fact]
        public void ApplyConsigneeDetails_WithFullConsignee_MapsAllFields()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-220",
                "consigneeParty",
                name: "Buyer Co",
                line1: "1 Buy St",
                line2: "Apt 3",
                city: "Bristol",
                postcode: "BS1 1AA",
                country: "GB",
                email: "buyer@example.com",
                phone: "01234 000001");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("Buyer Co", created.defraimp_consigneecompanyname);
            Assert.Equal("1 Buy St", created.defraimp_consigneeaddressaddressline1);
            Assert.Equal("Apt 3", created.defraimp_consigneeaddressaddressline2);
            Assert.Equal("Bristol", created.defraimp_consigneeaddresscity);
            Assert.Equal("BS1 1AA", created.defraimp_consigneeaddresspostalzipcode);
            Assert.Equal("buyer@example.com", created.defraimp_consigneeaddressemail);
            Assert.Equal("01234 000001", created.defraimp_consigneeaddresstelephone);
        }

        /// <summary>
        /// Tests that ApplyConsigneeDetails does not set any fields when ConsigneeParty is absent.
        /// </summary>
        [Fact]
        public void ApplyConsigneeDetails_WithNullConsignee_DoesNotSetAnyFields()
        {
            // Arrange — message has specifiedConsignment but no consigneeParty
            var message = BuildMessageWithEmptyConsignment("INS-221", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_consigneecompanyname);
            Assert.Null(created.defraimp_consigneeaddressemail);
        }

        // ── ApplyImporterDetails ──────────────────────────────────────────────

        /// <summary>
        /// Tests that ApplyImporterDetails maps all importer fields when a full importer party is present.
        /// </summary>
        [Fact]
        public void ApplyImporterDetails_WithFullImporter_MapsAllFields()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-230",
                "importer",
                name: "Importer Co",
                line1: "2 Import Rd",
                line2: null,
                city: "Leeds",
                postcode: "LS1 1BB",
                country: "GB",
                email: "imp@example.com",
                phone: "01234 000002");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("Importer Co", created.defraimp_importercompanyname);
            Assert.Equal("2 Import Rd", created.defraimp_importeraddressaddressline1);
            Assert.Equal("Leeds", created.defraimp_importeraddresscity);
            Assert.Equal("LS1 1BB", created.defraimp_importeraddresspostalzipcode);
            Assert.Equal("imp@example.com", created.defraimp_importeraddressemail);
        }

        /// <summary>
        /// Tests that ApplyImporterDetails does not set any fields when Importer is absent.
        /// </summary>
        [Fact]
        public void ApplyImporterDetails_WithNullImporter_DoesNotSetAnyFields()
        {
            // Arrange
            var message = BuildMessageWithEmptyConsignment("INS-231", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_importercompanyname);
        }

        // ── ApplyConsignorDetails ─────────────────────────────────────────────

        /// <summary>
        /// Tests that ApplyConsignorDetails maps all consignor fields when a full consignor party is present.
        /// </summary>
        [Fact]
        public void ApplyConsignorDetails_WithFullConsignor_MapsAllFields()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-240",
                "consignorParty",
                name: "Seller Co",
                line1: "3 Sell Ave",
                line2: null,
                city: "Paris",
                postcode: "75001",
                country: "FR",
                email: "seller@example.com",
                phone: "01234 000003");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("Seller Co", created.defraimp_consignorcompanyname);
            Assert.Equal("3 Sell Ave", created.defraimp_consignoraddressaddressline1);
            Assert.Equal("Paris", created.defraimp_consignoraddresscity);
            Assert.Equal("seller@example.com", created.defraimp_consignoraddressemail);
        }

        /// <summary>
        /// Tests that ApplyConsignorDetails does not set any fields when ConsignorParty is absent.
        /// </summary>
        [Fact]
        public void ApplyConsignorDetails_WithNullConsignor_DoesNotSetAnyFields()
        {
            // Arrange
            var message = BuildMessageWithEmptyConsignment("INS-241", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_consignorcompanyname);
        }

        // ── ApplyPlaceOfOriginDetails ─────────────────────────────────────────

        /// <summary>
        /// Tests that ApplyPlaceOfOriginDetails maps all place-of-origin fields when a despatch party is present.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfOriginDetails_WithFullDespatchParty_MapsAllFields()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-250",
                "despatchParty",
                name: "Origin Farm",
                line1: "4 Farm Ln",
                line2: null,
                city: "Lyon",
                postcode: "69001",
                country: "FR",
                email: "farm@example.com",
                phone: "01234 000004");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("Origin Farm", created.defraimp_PlaceofOriginCompanyName);
            Assert.Equal("4 Farm Ln", created.defraimp_PlaceofOriginAddressLine1);
            Assert.Equal("Lyon", created.defraimp_PlaceofOriginCity);
            Assert.Equal("farm@example.com", created.defraimp_PlaceofOriginEmail);
        }

        /// <summary>
        /// Tests that ApplyPlaceOfOriginDetails does not set any fields when DespatchParty is absent.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfOriginDetails_WithNullDespatchParty_DoesNotSetAnyFields()
        {
            // Arrange
            var message = BuildMessageWithEmptyConsignment("INS-251", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_PlaceofOriginCompanyName);
        }

        // ── ApplyPlaceOfDestinationDetails ────────────────────────────────────

        /// <summary>
        /// Tests that ApplyPlaceOfDestinationDetails maps all place-of-destination fields when a delivery party is present.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfDestinationDetails_WithFullDeliveryParty_MapsAllFields()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-260",
                "deliveryParty",
                name: "Dest Farm",
                line1: "5 Dest Rd",
                line2: null,
                city: "Leeds",
                postcode: "LS1 1CC",
                country: "GB",
                email: "dest@example.com",
                phone: "01234 000005");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("Dest Farm", created.defraimp_placeofdestinationcompanyname);
            Assert.Equal("5 Dest Rd", created.defraimp_placeofdestinationaddressaddressline1);
            Assert.Equal("Leeds", created.defraimp_placeofdestinationaddresscity);
            Assert.Equal("dest@example.com", created.defraimp_placeofdestinationaddressemail);
        }

        /// <summary>
        /// Tests that ApplyPlaceOfDestinationDetails does not set any fields when DeliveryParty is absent.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfDestinationDetails_WithNullDeliveryParty_DoesNotSetAnyFields()
        {
            // Arrange
            var message = BuildMessageWithEmptyConsignment("INS-261", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_placeofdestinationcompanyname);
        }

        // ── ResolvePermanentAddressFlag ────────────────────────────────────────

        /// <summary>
        /// Tests that ResolvePermanentAddressFlag returns true when the delivery party address
        /// matches the permanent location address on the product instance.
        /// </summary>
        [Fact]
        public void ResolvePermanentAddressFlag_WhenAddressesMatch_SetsFieldToTrue()
        {
            // Arrange
            var message = BuildMessageWithPermanentAddress(
                "INS-270",
                deliveryAddress: new[] { "5 Dest Rd", "Leeds", "LS1 1CC", "GB" },
                permanentAddress: new[] { "5 Dest Rd", "Leeds", "LS1 1CC", "GB" });

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.True(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        /// <summary>
        /// Tests that ResolvePermanentAddressFlag returns false when the delivery party address
        /// does not match the permanent location address on the product instance.
        /// </summary>
        [Fact]
        public void ResolvePermanentAddressFlag_WhenAddressesDiffer_SetsFieldToFalse()
        {
            // Arrange
            var message = BuildMessageWithPermanentAddress(
                "INS-271",
                deliveryAddress: new[] { "5 Dest Rd", "Leeds", "LS1 1CC", "GB" },
                permanentAddress: new[] { "99 Other St", "York", "YO1 1XX", "GB" });

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.False(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        /// <summary>
        /// Tests that ResolvePermanentAddressFlag returns null when there are no consignment items.
        /// </summary>
        [Fact]
        public void ResolvePermanentAddressFlag_WithNoConsignmentItems_SetsFieldToNull()
        {
            // Arrange — delivery party present but no includedConsignmentItem
            var message = BuildMessageWithParty(
                "INS-272",
                "deliveryParty",
                name: "Dest Farm",
                line1: "5 Dest Rd",
                line2: null,
                city: "Leeds",
                postcode: "LS1 1CC",
                country: "GB",
                email: "dest@example.com",
                phone: "01234 000005");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_isplaceofdestinationthepermanentaddress);
        }

        // ── ApplyTransporterDetails ───────────────────────────────────────────

        /// <summary>
        /// Tests that ApplyTransporterDetails maps all transporter fields including party type code.
        /// </summary>
        [Fact]
        public void ApplyTransporterDetails_WithFullCarrier_MapsAllFields()
        {
            // Arrange
            var message = BuildMessageWithCarrier(
                "INS-280",
                name: "FastFreight",
                carrierIdentifier: "FF-99",
                line1: "6 Carrier Way",
                city: "Dover",
                postcode: "CT16 1AA",
                country: "GB",
                partyTypeCode: "CT1");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("FastFreight", created.defraimp_transportercompanyname);
            Assert.Equal("FF-99", created.defraimp_transporterapprovalnumber);
            Assert.Equal("6 Carrier Way", created.defraimp_transporteraddressaddressline1);
            Assert.Equal("Dover", created.defraimp_transporteraddresscity);
            Assert.Equal("CT16 1AA", created.defraimp_transporteraddresspostalzipcode);
            Assert.Equal("CT1", created.defraimp_transportertype);
        }

        /// <summary>
        /// Tests that ApplyTransporterDetails does not set any fields when Carrier is absent.
        /// </summary>
        [Fact]
        public void ApplyTransporterDetails_WithNullCarrier_DoesNotSetAnyFields()
        {
            // Arrange
            var message = BuildMessageWithEmptyConsignment("INS-281", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_transportercompanyname);
            Assert.Null(created.defraimp_transporterapprovalnumber);
        }

        // ── ResolveMeansOfTransportType / ApplyTransportMovementDetails ────────

        /// <summary>
        /// Tests that ApplyTransportMovementDetails maps modeCode 1 to "Ship".
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithModeCode1_SetsTransportTypeToShip()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithTransport("INS-290", modeCode: 1, arrivalDate: "2024-09-01 06:00:00", transportId: "V1", documentId: "BL-1"));

            Assert.Equal("Ship", created.defraimp_MeansofTransporttoEntryPointType);
        }

        /// <summary>
        /// Tests that ApplyTransportMovementDetails maps modeCode 2 to "Railway Wagon".
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithModeCode2_SetsTransportTypeToRailwayWagon()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithTransport("INS-291", modeCode: 2, arrivalDate: "2024-09-01 06:00:00", transportId: "T1", documentId: null));

            Assert.Equal("Railway Wagon", created.defraimp_MeansofTransporttoEntryPointType);
        }

        /// <summary>
        /// Tests that ApplyTransportMovementDetails maps modeCode 3 to "Road Vehicle".
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithModeCode3_SetsTransportTypeToRoadVehicle()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithTransport("INS-292", modeCode: 3, arrivalDate: "2024-09-01 06:00:00", transportId: "R1", documentId: null));

            Assert.Equal("Road Vehicle", created.defraimp_MeansofTransporttoEntryPointType);
        }

        /// <summary>
        /// Tests that ApplyTransportMovementDetails maps modeCode 4 to "Aeroplane".
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithModeCode4_SetsTransportTypeToAeroplane()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithTransport("INS-293", modeCode: 4, arrivalDate: "2024-09-01 06:00:00", transportId: "A1", documentId: null));

            Assert.Equal("Aeroplane", created.defraimp_MeansofTransporttoEntryPointType);
        }

        /// <summary>
        /// Tests that ApplyTransportMovementDetails sets transport type to null for an unknown modeCode.
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithUnknownModeCode_SetsTransportTypeToNull()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithTransport("INS-294", modeCode: 99, arrivalDate: "2024-09-01 06:00:00", transportId: "X1", documentId: null));

            Assert.Null(created.defraimp_MeansofTransporttoEntryPointType);
        }

        /// <summary>
        /// Tests that ApplyTransportMovementDetails sets the arrival date, transport ID, and document.
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithFullTransportMovement_MapsAllFields()
        {
            // Arrange
            var created = this.CaptureCreatedEntity(BuildMessageWithTransport("INS-295", modeCode: 1, arrivalDate: "2024-09-01 06:00:00", transportId: "VESSEL-01", documentId: "BL-001"));

            // Assert
            Assert.Equal(new DateTime(2024, 9, 1, 6, 0, 0), created.defraimp_ArrivalDate);
            Assert.Equal("VESSEL-01", created.defraimp_MeansofTransporttoEntryPointId);
            Assert.Equal("BL-001", created.defraimp_MeansofTransporttoEntryPointDocument);
        }

        /// <summary>
        /// Tests that ApplyTransportMovementDetails sets arrival date to null when the date string is invalid.
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithInvalidArrivalDate_SetsArrivalDateToNull()
        {
            var created = this.CaptureCreatedEntity(BuildMessageWithTransport("INS-296", modeCode: 1, arrivalDate: "not-a-date", transportId: "V1", documentId: null));

            Assert.Null(created.defraimp_ArrivalDate);
        }

        /// <summary>
        /// Tests that ApplyTransportMovementDetails does not set any transport fields when no transport movement is present.
        /// </summary>
        [Fact]
        public void ApplyTransportMovementDetails_WithNoTransportMovement_DoesNotSetAnyFields()
        {
            var message = BuildMessageWithEmptyConsignment("INS-297", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            Assert.Null(created.defraimp_MeansofTransporttoEntryPointType);
            Assert.Null(created.defraimp_MeansofTransporttoEntryPointId);
            Assert.Null(created.defraimp_ArrivalDate);
        }

        /// <summary>
        /// Tests that one commodity complement is created per included trade line item
        /// and that mapped fields are populated correctly.
        /// </summary>
        [Fact]
        public void ApplyConsignmentItemDetails_WhenTradeLineItemsExist_CreatesCommodityComplementsWithMappedFields()
        {
            // Arrange
            var importerNotificationId = Guid.NewGuid();

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(importerNotificationId);

            OrganizationRequestCollection capturedRequests = null;
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(r => capturedRequests = ((ExecuteMultipleRequest)r).Requests)
                .Returns(new ExecuteMultipleResponse());

            var message = this.BuildMessageWithIncludedTradeLineItems("INS-CC-001", 1, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(capturedRequests);

            var complements = new List<defraimp_commoditycomplement>();
            foreach (var request in capturedRequests)
            {
                if (request is CreateRequest createRequest && createRequest.Target.LogicalName == defraimp_commoditycomplement.EntityLogicalName)
                {
                    complements.Add((defraimp_commoditycomplement)createRequest.Target);
                }
            }

            Assert.Equal(2, complements.Count);

            var first = complements[0];
            Assert.NotNull(first.defraimp_ImporterNotificationId);
            Assert.Equal(importerNotificationId, first.defraimp_ImporterNotificationId.Id);
            Assert.Equal("12", first.defraimp_NumberofAnimals);
            Assert.Equal(3, first.defraimp_NumberofPackages);
            Assert.Equal("Canis lupus", first.defraimp_name);
            Assert.Equal("01012100", first.defraimp_commodityid);
            Assert.Equal("Dog, Mammal", first.defraimp_commoditydescription);
            Assert.Equal("Canis lupus", first.defraimp_speciesname);
            Assert.Equal("Dog", first.defraimp_speciescommonname);

            var second = complements[1];
            Assert.Equal("5", second.defraimp_NumberofAnimals);
            Assert.Equal(1, second.defraimp_NumberofPackages);
            Assert.Equal("Felis catus", second.defraimp_name);
            Assert.Equal("01061900", second.defraimp_commodityid);
            Assert.Equal("Cat", second.defraimp_commoditydescription);
            Assert.Equal("Felis catus", second.defraimp_speciesname);
            Assert.Equal("Cat", second.defraimp_speciescommonname);
        }

        /// <summary>
        /// Tests that existing commodity complements are deleted when an importer notification is updated.
        /// </summary>
        [Fact]
        public void DeleteExistingConsignmentItems_WhenUpdatingExistingNotification_DeletesExistingCommodityComplements()
        {
            // Arrange
            var existingId = Guid.NewGuid();
            var commodityId1 = Guid.NewGuid();
            var commodityId2 = Guid.NewGuid();

            var existingRecord = new defraimp_ImporterNotification
            {
                Id = existingId,
                defraimp_ImporterNotificationId = existingId,
                defraimp_Name = "INS-DEL-001",
                defraimp_AggregateVersion = 1,
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingRecord);

            this.Service.ReturnsRecords(
                defraimp_commoditycomplement.EntityLogicalName,
                new defraimp_commoditycomplement { Id = commodityId1 },
                new defraimp_commoditycomplement { Id = commodityId2 });

            OrganizationRequestCollection capturedRequests = null;
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(r => capturedRequests = ((ExecuteMultipleRequest)r).Requests)
                .Returns(new ExecuteMultipleResponse());

            var message = BuildMessage("INS-DEL-001", 2, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(capturedRequests);

            this.Service.Verify(o => o.Update(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)), Times.Once);

            var deletedIds = new List<Guid>();
            foreach (var request in capturedRequests)
            {
                if (request is DeleteRequest deleteRequest && deleteRequest.Target.LogicalName == defraimp_commoditycomplement.EntityLogicalName)
                {
                    deletedIds.Add(deleteRequest.Target.Id);
                }
            }

            Assert.Contains(commodityId1, deletedIds);
            Assert.Contains(commodityId2, deletedIds);
            Assert.Equal(2, deletedIds.Count);
        }

        // ── PopulateConsignmentDetails: FinalDestinationLocation / UnloadingBaseportLocation ──

        /// <summary>
        /// Tests that PopulateConsignmentDetails sets the CPH number and port of entry from
        /// the final destination location and unloading baseport location.
        /// </summary>
        [Fact]
        public void PopulateConsignmentDetails_WithFinalDestinationAndUnloadingBaseport_SetsCphNumberAndPortOfEntry()
        {
            // Arrange
            var message = BuildMessageWithLocations("INS-300", finalDestinationIdentifier: "CPH-123", unloadingBaseportIdentifier: "PORT-456");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("CPH-123", created.defraimp_cphnumber);
            Assert.Equal("PORT-456", created.defraimp_portofentry);
        }

        /// <summary>
        /// Tests that a commodity complement's number-of-animals, number-of-packages, commodity ID,
        /// and commodity description fields are all null when the trade line item has no
        /// specifiedLineTradeDelivery, physicalReferencedLogisticsPackage, applicableClassification,
        /// or description data (exercises the null-returning branches of GetNumberOfAnimals,
        /// GetNumberOfPackages, GetCommodityId, and GetCommodityDescription).
        /// </summary>
        [Fact]
        public void ApplyConsignmentItemDetails_WhenTradeLineItemHasNoOptionalData_CreatesCommodityComplementWithNullFields()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            OrganizationRequestCollection capturedRequests = null;
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(r => capturedRequests = ((ExecuteMultipleRequest)r).Requests)
                .Returns(new ExecuteMultipleResponse());

            var message = this.BuildMessageWithMinimalTradeLineItem("INS-CC-002", "Loris tardigradus", "Slow Loris");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(capturedRequests);

            var complement = capturedRequests
                .OfType<CreateRequest>()
                .Select(r => r.Target)
                .OfType<defraimp_commoditycomplement>()
                .Single();

            Assert.Null(complement.defraimp_NumberofAnimals);
            Assert.Null(complement.defraimp_NumberofPackages);
            Assert.Null(complement.defraimp_commodityid);
            Assert.Null(complement.defraimp_commoditydescription);
            Assert.Equal("Loris tardigradus", complement.defraimp_name);
            Assert.Equal("Loris tardigradus", complement.defraimp_speciesname);
            Assert.Equal("Slow Loris", complement.defraimp_speciescommonname);
        }

        /// <summary>
        /// Tests that PopulateConsignmentDetails does not set the CPH number or port of entry
        /// when the final destination location and unloading baseport location are absent.
        /// </summary>
        [Fact]
        public void PopulateConsignmentDetails_WithNoLocations_DoesNotSetCphNumberOrPortOfEntry()
        {
            // Arrange
            var message = BuildMessageWithEmptyConsignment("INS-301", 1, "SUBMITTED");
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_cphnumber);
            Assert.Null(created.defraimp_portofentry);
        }

        /// <summary>
        /// Tests that ApplyConsignmentItemDetails does not attempt to create any commodity
        /// complements when the newly created importer notification's Id is Guid.Empty.
        /// </summary>
        [Fact]
        public void ApplyConsignmentItemDetails_WhenImporterNotificationIdIsEmpty_DoesNotCreateComplements()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.Empty);

            var message = this.BuildMessageWithIncludedTradeLineItems("INS-CC-003", 1, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            this.Service.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that ApplyConsignmentItemDetails does not create any commodity complements
        /// when there are no included consignment items on the specified consignment.
        /// </summary>
        [Fact]
        public void ApplyConsignmentItemDetails_WithNoIncludedConsignmentItems_DoesNotCreateAnyComplements()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessageWithEmptyConsignment("INS-CC-004", 1, "SUBMITTED");

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            this.Service.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that ApplyConsignmentItemDetails processes each included consignment item in turn,
        /// creating commodity complements for every consignment item's trade line items.
        /// </summary>
        [Fact]
        public void ApplyConsignmentItemDetails_WithMultipleConsignmentItems_CreatesComplementsForEachConsignmentItem()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var capturedBatches = new List<OrganizationRequestCollection>();
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(r => capturedBatches.Add(((ExecuteMultipleRequest)r).Requests))
                .Returns(new ExecuteMultipleResponse());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""INS-CC-005"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    {{
                      ""includedTradeLineItem"": [
                        {{ ""scientificName"": ""Canis lupus"", ""commonName"": ""Dog"" }}
                      ]
                    }},
                    {{
                      ""includedTradeLineItem"": [
                        {{ ""scientificName"": ""Felis catus"", ""commonName"": ""Cat"" }}
                      ]
                    }}
                  ]
                }}
              }}
            }}";

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal(2, capturedBatches.Count);

            var complements = capturedBatches
                .SelectMany(b => b.OfType<CreateRequest>())
                .Select(r => r.Target)
                .OfType<defraimp_commoditycomplement>()
                .ToList();

            Assert.Equal(2, complements.Count);
            Assert.Contains(complements, c => c.defraimp_name == "Canis lupus");
            Assert.Contains(complements, c => c.defraimp_name == "Felis catus");
        }

        /// <summary>
        /// Tests that ApplyConsignmentItemDetails safely skips a null entry within the
        /// included consignment item array, still processing the remaining valid entries.
        /// </summary>
        [Fact]
        public void ApplyConsignmentItemDetails_WithNullConsignmentItemInArray_SkipsNullEntry()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var capturedBatches = new List<OrganizationRequestCollection>();
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(r => capturedBatches.Add(((ExecuteMultipleRequest)r).Requests))
                .Returns(new ExecuteMultipleResponse());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""INS-CC-006"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    null,
                    {{
                      ""includedTradeLineItem"": [
                        {{ ""scientificName"": ""Canis lupus"", ""commonName"": ""Dog"" }}
                      ]
                    }}
                  ]
                }}
              }}
            }}";

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);

            var complements = capturedBatches
                .SelectMany(b => b.OfType<CreateRequest>())
                .Select(r => r.Target)
                .OfType<defraimp_commoditycomplement>()
                .ToList();

            var complement = Assert.Single(complements);
            Assert.Equal("Canis lupus", complement.defraimp_name);
        }

        /// <summary>
        /// Tests that ApplyTradeLineItemDetails does not call ExecuteMultiple when the
        /// included trade line item array is empty.
        /// </summary>
        [Fact]
        public void ApplyTradeLineItemDetails_WithNoTradeLineItems_DoesNotCallExecuteMultiple()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""INS-CC-007"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    {{ ""includedTradeLineItem"": [] }}
                  ]
                }}
              }}
            }}";

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            this.Service.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that ApplyTradeLineItemDetails skips null entries within the included trade
        /// line item array, creating a commodity complement only for the non-null entry.
        /// </summary>
        [Fact]
        public void ApplyTradeLineItemDetails_WithNullTradeLineItemInArray_SkipsNullEntries()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            OrganizationRequestCollection capturedRequests = null;
            this.Service
                .Setup(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()))
                .Callback<OrganizationRequest>(r => capturedRequests = ((ExecuteMultipleRequest)r).Requests)
                .Returns(new ExecuteMultipleResponse());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""INS-CC-008"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    {{
                      ""includedTradeLineItem"": [
                        null,
                        {{ ""scientificName"": ""Loris tardigradus"", ""commonName"": ""Slow Loris"" }}
                      ]
                    }}
                  ]
                }}
              }}
            }}";

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(capturedRequests);

            var complement = capturedRequests
                .OfType<CreateRequest>()
                .Select(r => r.Target)
                .OfType<defraimp_commoditycomplement>()
                .Single();

            Assert.Equal("Loris tardigradus", complement.defraimp_name);
        }

        /// <summary>
        /// Tests that ApplyTradeLineItemDetails does not call ExecuteMultiple when every
        /// entry in the included trade line item array is null.
        /// </summary>
        [Fact]
        public void ApplyTradeLineItemDetails_WithOnlyNullTradeLineItems_DoesNotCallExecuteMultiple()
        {
            // Arrange
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""INS-CC-009"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    {{
                      ""includedTradeLineItem"": [
                        null,
                        null
                      ]
                    }}
                  ]
                }}
              }}
            }}";

            // Act
            var result = this.Upsert(message);

            // Assert
            Assert.True(result.Item1);
            this.Service.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        // ── ApplyOriginDetails: defraimp_CountryofOriginId ──────────────────────

        /// <summary>
        /// Tests that ApplyOriginDetails sets the country of origin lookup when the origin
        /// country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyOriginDetails_WithMatchingOriginCountry_SetsCountryOfOriginId()
        {
            // Arrange
            var frCountry = new defra_country { defra_isocodealpha2 = "FR" };
            frCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, frCountry);

            var message = BuildMessageWithOriginCountry("INS-310", 1, "SUBMITTED", countryCode: "FR", regionIdentifier: null);
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_CountryofOriginId);
            Assert.Equal(frCountry.Id, created.defraimp_CountryofOriginId.Id);
        }

        /// <summary>
        /// Tests that ApplyOriginDetails does not set the country of origin lookup when the
        /// origin country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyOriginDetails_WithUnknownOriginCountry_DoesNotSetCountryOfOriginId()
        {
            // Arrange — country lookup returns nothing for "ZZ" (default constructor mock)
            var message = BuildMessageWithOriginCountry("INS-311", 1, "SUBMITTED", countryCode: "ZZ", regionIdentifier: null);
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_CountryofOriginId);
        }

        // ── ApplyConsigneeDetails: defraimp_ConsigneeAddressCountryId ───────────

        /// <summary>
        /// Tests that ApplyConsigneeDetails sets the consignee address country lookup when the
        /// consignee's postal address country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyConsigneeDetails_WithMatchingCountry_SetsConsigneeAddressCountryId()
        {
            // Arrange
            var gbCountry = new defra_country { defra_isocodealpha2 = "GB" };
            gbCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, gbCountry);

            var message = BuildMessageWithParty(
                "INS-320",
                "consigneeParty",
                name: "Buyer Co",
                line1: "1 Buy St",
                line2: null,
                city: "Bristol",
                postcode: "BS1 1AA",
                country: "GB",
                email: "buyer@example.com",
                phone: "01234 000001");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_ConsigneeAddressCountryId);
            Assert.Equal(gbCountry.Id, created.defraimp_ConsigneeAddressCountryId.Id);
        }

        /// <summary>
        /// Tests that ApplyConsigneeDetails does not set the consignee address country lookup
        /// when the consignee's postal address country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyConsigneeDetails_WithUnknownCountry_DoesNotSetConsigneeAddressCountryId()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-321",
                "consigneeParty",
                name: "Buyer Co",
                line1: "1 Buy St",
                line2: null,
                city: "Bristol",
                postcode: "BS1 1AA",
                country: "ZZ",
                email: "buyer@example.com",
                phone: "01234 000001");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_ConsigneeAddressCountryId);
        }

        // ── ApplyImporterDetails: defraimp_ImporterAddressCountryid ─────────────

        /// <summary>
        /// Tests that ApplyImporterDetails sets the importer address country lookup when the
        /// importer's postal address country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyImporterDetails_WithMatchingCountry_SetsImporterAddressCountryId()
        {
            // Arrange
            var gbCountry = new defra_country { defra_isocodealpha2 = "GB" };
            gbCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, gbCountry);

            var message = BuildMessageWithParty(
                "INS-330",
                "importer",
                name: "Importer Co",
                line1: "2 Import Rd",
                line2: null,
                city: "Leeds",
                postcode: "LS1 1BB",
                country: "GB",
                email: "imp@example.com",
                phone: "01234 000002");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_ImporterAddressCountryid);
            Assert.Equal(gbCountry.Id, created.defraimp_ImporterAddressCountryid.Id);
        }

        /// <summary>
        /// Tests that ApplyImporterDetails does not set the importer address country lookup
        /// when the importer's postal address country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyImporterDetails_WithUnknownCountry_DoesNotSetImporterAddressCountryId()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-331",
                "importer",
                name: "Importer Co",
                line1: "2 Import Rd",
                line2: null,
                city: "Leeds",
                postcode: "LS1 1BB",
                country: "ZZ",
                email: "imp@example.com",
                phone: "01234 000002");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_ImporterAddressCountryid);
        }

        // ── ApplyConsignorDetails: defraimp_ConsignorAddressCountryid ───────────

        /// <summary>
        /// Tests that ApplyConsignorDetails sets the consignor address country lookup when the
        /// consignor's postal address country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyConsignorDetails_WithMatchingCountry_SetsConsignorAddressCountryId()
        {
            // Arrange
            var frCountry = new defra_country { defra_isocodealpha2 = "FR" };
            frCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, frCountry);

            var message = BuildMessageWithParty(
                "INS-340",
                "consignorParty",
                name: "Seller Co",
                line1: "3 Sell Ave",
                line2: null,
                city: "Paris",
                postcode: "75001",
                country: "FR",
                email: "seller@example.com",
                phone: "01234 000003");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_ConsignorAddressCountryid);
            Assert.Equal(frCountry.Id, created.defraimp_ConsignorAddressCountryid.Id);
        }

        /// <summary>
        /// Tests that ApplyConsignorDetails does not set the consignor address country lookup
        /// when the consignor's postal address country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyConsignorDetails_WithUnknownCountry_DoesNotSetConsignorAddressCountryId()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-341",
                "consignorParty",
                name: "Seller Co",
                line1: "3 Sell Ave",
                line2: null,
                city: "Paris",
                postcode: "75001",
                country: "ZZ",
                email: "seller@example.com",
                phone: "01234 000003");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_ConsignorAddressCountryid);
        }

        // ── ApplyPlaceOfOriginDetails: defraimp_PlaceofOriginCountryId ──────────

        /// <summary>
        /// Tests that ApplyPlaceOfOriginDetails sets the place-of-origin country lookup when the
        /// despatch party's postal address country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfOriginDetails_WithMatchingCountry_SetsPlaceOfOriginCountryId()
        {
            // Arrange
            var frCountry = new defra_country { defra_isocodealpha2 = "FR" };
            frCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, frCountry);

            var message = BuildMessageWithParty(
                "INS-350",
                "despatchParty",
                name: "Origin Farm",
                line1: "4 Farm Ln",
                line2: null,
                city: "Lyon",
                postcode: "69001",
                country: "FR",
                email: "farm@example.com",
                phone: "01234 000004");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_PlaceofOriginCountryId);
            Assert.Equal(frCountry.Id, created.defraimp_PlaceofOriginCountryId.Id);
        }

        /// <summary>
        /// Tests that ApplyPlaceOfOriginDetails does not set the place-of-origin country lookup
        /// when the despatch party's postal address country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfOriginDetails_WithUnknownCountry_DoesNotSetPlaceOfOriginCountryId()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-351",
                "despatchParty",
                name: "Origin Farm",
                line1: "4 Farm Ln",
                line2: null,
                city: "Lyon",
                postcode: "69001",
                country: "ZZ",
                email: "farm@example.com",
                phone: "01234 000004");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_PlaceofOriginCountryId);
        }

        // ── ApplyTransporterDetails: defraimp_TransporterAddressCountryId ──────────

        /// <summary>
        /// Tests that ApplyTransporterDetails sets the transporter country lookup when the
        /// carrier's postal address country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyTransporterDetails_WithMatchingCountry_SetsTransporterCountryId()
        {
            // Arrange
            var frCountry = new defra_country { defra_isocodealpha2 = "FR" };
            frCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, frCountry);

            var message = BuildMessageWithCarrier(
                "INS-280",
                name: "FastFreight",
                carrierIdentifier: "FF-99",
                line1: "6 Carrier Way",
                city: "Dover",
                postcode: "CT16 1AA",
                country: "FR",
                partyTypeCode: "CT1");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_TransporterAddressCountryid);
            Assert.Equal(frCountry.Id, created.defraimp_TransporterAddressCountryid.Id);
        }

        /// <summary>
        /// Tests that ApplyTransporterDetails does not set the transporter country lookup
        /// when the carrier's postal address country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyTransporterDetails_WithUnknownCountry_DoesNotSetTransporterCountryId()
        {
            // Arrange
            var message = BuildMessageWithCarrier(
                "INS-280",
                name: "FastFreight",
                carrierIdentifier: "FF-99",
                line1: "6 Carrier Way",
                city: "Dover",
                postcode: "CT16 1AA",
                country: "ZZ",
                partyTypeCode: "CT1");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_TransporterAddressCountryid);
        }

        // ── ApplyPlaceOfDestinationDetails: defraimp_PlaceofDestinationCountryId ──────────

        /// <summary>
        /// Tests that ApplyPlaceOfDestination Details sets the place-of-destination country lookup when the
        /// delivery party's postal address country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfDestinationDetails_WithMatchingCountry_SetsPlaceOfDestinationCountryId()
        {
            // Arrange
            var frCountry = new defra_country { defra_isocodealpha2 = "FR" };
            frCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, frCountry);

            var message = BuildMessageWithParty(
                "INS-350",
                "deliveryParty",
                name: "Destination Farm",
                line1: "4 Farm Ln",
                line2: null,
                city: "Lyon",
                postcode: "69001",
                country: "FR",
                email: "farm@example.com",
                phone: "01234 000004");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_PlaceofDestinationCountryid);
            Assert.Equal(frCountry.Id, created.defraimp_PlaceofDestinationCountryid.Id);
        }

        /// <summary>
        /// Tests that ApplyPlaceOfDestinationDetails does not set the place-of-destination country lookup
        /// when the delivery party's postal address country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyPlaceOfDestinationDetails_WithUnknownCountry_DoesNotSetPlaceOfDestinationCountryId()
        {
            // Arrange
            var message = BuildMessageWithParty(
                "INS-351",
                "deliveryParty",
                name: "Destination Farm",
                line1: "4 Farm Ln",
                line2: null,
                city: "Lyon",
                postcode: "69001",
                country: "ZZ",
                email: "farm@example.com",
                phone: "01234 000004");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_PlaceofDestinationCountryid);
        }

        // ── ApplyIssuerDetails: defraimp_PersonResponsibleCountryId ──────────

        /// <summary>
        /// Tests that ApplyIssuerDetails sets the person responsible country lookup when the
        /// issuer's postal address country code matches a known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyPersonResponsibleDetails_WithMatchingCountry_SetsPersonResponsibleCountryId()
        {
            // Arrange
            var frCountry = new defra_country { defra_isocodealpha2 = "FR" };
            frCountry.Id = Guid.NewGuid();

            this.Service.ReturnsRecords(defra_country.EntityLogicalName, frCountry);

            var message = BuildMessageWithIssuer(
                "INS-350",
                1,
                "SUBMITTED",
                issuerName: "Test Co",
                line1: "1 St",
                line2: null,
                city: "City",
                postcode: "AA1 1AA",
                personName: null,
                email: null,
                phone: null,
                country: "FR");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.NotNull(created.defraimp_PersonResponsibleCountryId);
            Assert.Equal(frCountry.Id, created.defraimp_PersonResponsibleCountryId.Id);
        }

        /// <summary>
        /// Tests that ApplyIssuerDetails does not set the person responsible country lookup
        /// when the issuer's postal address country code does not match any known Dataverse country.
        /// </summary>
        [Fact]
        public void ApplyPersonResponsibleDetails_WithUnknownCountry_DoesNotSetPersonResponsibleCountryId()
        {
            // Arrange
            var message = BuildMessageWithIssuer(
                "INS-351",
                1,
                "SUBMITTED",
                issuerName: "Test Co",
                line1: "1 St",
                line2: null,
                city: "City",
                postcode: "AA1 1AA",
                personName: null,
                email: null,
                phone: null,
                country: "ZZ");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_PersonResponsibleCountryId);
        }

        // ── ApplySubmissionDetails: defraimp_submittedbydisplayname ─────────────

        /// <summary>
        /// Tests that ApplySubmissionDetails sets the submitted-by display name on the newly
        /// created importer notification when the SUBMITTED status change has an actor.
        /// </summary>
        [Fact]
        public void ApplySubmissionDetails_WithActorPresent_SetsSubmittedByDisplayName()
        {
            // Arrange
            var message = BuildMessageWithStatusChangeActor("INS-360", 1, "SUBMITTED", "2024-01-01T09:00:00Z", "Jane Submitter");

            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("Jane Submitter", created.defraimp_submittedbydisplayname);
        }

        // ── ApplyLastUpdatedDetails: defraimp_lastupdatedbydisplayname ──────────

        /// <summary>
        /// Tests that ApplyLastUpdatedDetails sets the last-updated-by display name on the
        /// existing importer notification when the most recent status change has an actor.
        /// </summary>
        [Fact]
        public void ApplyLastUpdatedDetails_WithActorPresent_SetsLastUpdatedByDisplayName()
        {
            // Arrange
            var existingNotification = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "INS-361",
                defraimp_AggregateVersion = 1,
            };

            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, existingNotification);

            defraimp_ImporterNotification updated = null;
            this.Service
                .Setup(o => o.Update(It.IsAny<Entity>()))
                .Callback<Entity>(e => updated = (defraimp_ImporterNotification)e);

            var message = BuildMessageWithStatusChangeActor("INS-361", 2, "SUBMITTED", "2024-02-02T10:00:00Z", "John Updater");

            // Act
            this.Upsert(message);

            // Assert
            Assert.NotNull(updated);
            Assert.Equal("John Updater", updated.defraimp_lastupdatedbydisplayname);
        }

        // ── Private helpers ───────────────────────────────────────────────────
        private static string BuildMessageWithIssuer(
            string identifier,
            int aggregateVersion,
            string statusCode,
            string issuerName,
            string line1,
            string line2,
            string city,
            string postcode,
            string personName,
            string email,
            string phone,
            string country)
        {
            var contact = (personName != null || email != null || phone != null)
                ? $@", ""definedContact"": [{{ ""personName"": {ToJsonValue(personName)}, ""emailURIUniversalCommunication"": {ToJsonValue(email)}, ""telephoneUniversalCommunication"": {ToJsonValue(phone)} }}]"
                : string.Empty;

            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""{statusCode}"",
                  ""versionId"": 1,
                  ""issuer"": {{
                    ""name"": {ToJsonValue(issuerName)},
                    ""postalAddress"": {{
                      ""lineOne"": {ToJsonValue(line1)},
                      ""lineTwo"": {ToJsonValue(line2)},
                      ""cityName"": {ToJsonValue(city)},
                      ""postcodeCode"": {ToJsonValue(postcode)},
                      ""countryId"": {ToJsonValue(country)}
                    }}{contact}
                  }}
                }}
              }}
            }}";
        }

        private static string BuildMessageWithLocations(string identifier, string finalDestinationIdentifier, string unloadingBaseportIdentifier)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""finalDestinationLocation"": {{ ""identifier"": {ToJsonValue(finalDestinationIdentifier)} }},
                  ""unloadingBaseportLocation"": {{ ""identifier"": {ToJsonValue(unloadingBaseportIdentifier)} }}
                }}
              }}
            }}";
        }

        private static string BuildMessageWithOriginCountry(string identifier, int aggregateVersion, string statusCode, string countryCode, string regionIdentifier)
        {
            var subDivision = regionIdentifier != null
                ? $@"""subordinateTradeCountrySubDivision"": [{{ ""identifier"": ""{regionIdentifier}"" }}],"
                : string.Empty;

            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""{statusCode}"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""originCountry"": {{
                    {subDivision}
                    ""code"": {{ ""value"": ""{countryCode}"" }}
                  }}
                }}
              }}
            }}";
        }

        private static string BuildMessageWithParty(
            string identifier,
            string partyProperty,
            string name,
            string line1,
            string line2,
            string city,
            string postcode,
            string country,
            string email,
            string phone)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""{partyProperty}"": {{
                    ""name"": {ToJsonValue(name)},
                    ""postalAddress"": {{
                      ""lineOne"": {ToJsonValue(line1)},
                      ""lineTwo"": {ToJsonValue(line2)},
                      ""cityName"": {ToJsonValue(city)},
                      ""postcodeCode"": {ToJsonValue(postcode)},
                      ""countryId"": {ToJsonValue(country)}
                    }},
                    ""definedContact"": [{{
                      ""emailURIUniversalCommunication"": {ToJsonValue(email)},
                      ""telephoneUniversalCommunication"": {ToJsonValue(phone)}
                    }}]
                  }}
                }}
              }}
            }}";
        }

        private static string BuildMessageWithCarrier(
            string identifier,
            string name,
            string carrierIdentifier,
            string line1,
            string city,
            string postcode,
            string country,
            string partyTypeCode)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""carrier"": {{
                    ""name"": {ToJsonValue(name)},
                    ""identifier"": {ToJsonValue(carrierIdentifier)},
                    ""postalAddress"": {{
                      ""lineOne"": {ToJsonValue(line1)},
                      ""cityName"": {ToJsonValue(city)},
                      ""postcodeCode"": {ToJsonValue(postcode)},
                      ""countryId"": {ToJsonValue(country)}
                    }},
                    ""partyTypeCode"": [{{ ""value"": {ToJsonValue(partyTypeCode)} }}]
                  }}
                }}
              }}
            }}";
        }

        private static string BuildMessageWithTransport(string identifier, int modeCode, string arrivalDate, string transportId, string documentId)
        {
            var document = documentId != null
                ? $@"""transportContractRelatedReferencedDocument"": [{{ ""identifier"": ""{documentId}"" }}],"
                : string.Empty;

            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""mainCarriageLogisticsTransportMovement"": [{{
                    ""identifier"": ""{transportId}"",
                    ""modeCode"": {modeCode},
                    {document}
                    ""arrivalEvent"": [{{ ""scheduledOccurrenceDateTime"": ""{arrivalDate}"" }}]
                  }}]
                }}
              }}
            }}";
        }

        private static string BuildMessage(string identifier, int aggregateVersion, string notificationStatusCode)
        {
            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""{notificationStatusCode}"",
                  ""versionId"": 1
                }}
              }}
            }}";
        }

        private static string BuildMessageWithEmptyConsignment(string identifier, int aggregateVersion, string statusCode)
        {
            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""{statusCode}"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{}}
              }}
            }}";
        }

        private static string BuildMessageWithPermanentAddress(string identifier, string[] deliveryAddress, string[] permanentAddress)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""deliveryParty"": {{
                    ""name"": ""Dest Farm"",
                    ""postalAddress"": {{
                      ""lineOne"": ""{deliveryAddress[0]}"",
                      ""cityName"": ""{deliveryAddress[1]}"",
                      ""postcodeCode"": ""{deliveryAddress[2]}"",
                      ""countryId"": ""{deliveryAddress[3]}""
                    }}
                  }},
                  ""includedConsignmentItem"": [{{
                    ""includedTradeLineItem"": [{{
                      ""individualTradeProductInstance"": [{{
                        ""permanentLocation"": {{
                          ""postalAddress"": {{
                            ""lineOne"": ""{permanentAddress[0]}"",
                            ""cityName"": ""{permanentAddress[1]}"",
                            ""postcodeCode"": ""{permanentAddress[2]}"",
                            ""countryId"": ""{permanentAddress[3]}""
                          }}
                        }}
                      }}]
                    }}]
                  }}]
                }}
              }}
            }}";
        }

        private static string BuildMessageWithStatusChanges(string identifier, int aggregateVersion, string notificationStatusCode, string statusChangeDateChanged)
        {
            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""{notificationStatusCode}"",
                  ""versionId"": 1
                }}
              }},
              ""statusChanges"": [
                {{
                  ""status"": ""{notificationStatusCode}"",
                  ""dateChanged"": ""{statusChangeDateChanged}""
                }}
              ] 
            }}";
        }

        private static string BuildMessageWithStatusChangeActor(string identifier, int aggregateVersion, string notificationStatusCode, string statusChangeDateChanged, string actorDisplayName)
        {
            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""{notificationStatusCode}"",
                  ""versionId"": 1
                }}
              }},
              ""statusChanges"": [
                {{
                  ""status"": ""{notificationStatusCode}"",
                  ""dateChanged"": ""{statusChangeDateChanged}"",
                  ""actor"": {{
                    ""displayName"": {ToJsonValue(actorDisplayName)}
                  }}
                }}
              ]
            }}";
        }

        private static string PostalAddressJson(string lineOne, string lineTwo, string city, string postcode, string countryId)
        {
            return $@"{{
              ""lineOne"": {ToJsonValue(lineOne)},
              ""lineTwo"": {ToJsonValue(lineTwo)},
              ""cityName"": {ToJsonValue(city)},
              ""postcodeCode"": {ToJsonValue(postcode)},
              ""countryId"": {ToJsonValue(countryId)}
            }}";
        }

        // A delivery party with an optional postal address, and a first trade line item whose permanent location is
        // the JSON given (for example "{}" for a location without an address).
        private static string BuildMessageWithDestination(string identifier, string deliveryPostalAddressJson, string permanentLocationJson)
        {
            var deliveryAddress = deliveryPostalAddressJson == null
                ? string.Empty
                : $@", ""postalAddress"": {deliveryPostalAddressJson}";
            var permanentAddress = permanentLocationJson == "{}"
                ? "{}"
                : $@"{{ ""postalAddress"": {permanentLocationJson} }}";

            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""deliveryParty"": {{ ""name"": ""Dest Farm""{deliveryAddress} }},
                  ""includedConsignmentItem"": [{{
                    ""includedTradeLineItem"": [{{
                      ""individualTradeProductInstance"": [{{
                        ""permanentLocation"": {permanentAddress}
                      }}]
                    }}]
                  }}]
                }}
              }}
            }}";
        }

        private static string BuildMessageWithTwoCountries(string identifier, string issuerCountry, string consigneeCountry, string originCountry)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1,
                  ""issuer"": {{ ""name"": ""Issuer"", ""postalAddress"": {{ ""countryId"": ""{issuerCountry}"" }} }}
                }},
                ""specifiedConsignment"": {{
                  ""originCountry"": {{ ""code"": {{ ""value"": ""{originCountry}"" }} }},
                  ""consigneeParty"": {{ ""name"": ""Consignee"", ""postalAddress"": {{ ""countryId"": ""{consigneeCountry}"" }} }}
                }}
              }}
            }}";
        }

        private Tuple<bool, string, string> Upsert(string message)
        {
            var outputs = this.Invoke(MessageInput, message);
            return Tuple.Create((bool)outputs[ResponseOutput], (string)outputs[CategoryOutput], (string)outputs[MessageOutput]);
        }

        // Answers a read of the table with a failure, whichever way it reaches the service.
        private void ThrowsOnQuery(string logicalName, Exception exception)
        {
            this.Service
                .Setup(o => o.Execute(It.Is<OrganizationRequest>(request => request is RetrieveMultipleRequest
                    && ((RetrieveMultipleRequest)request).Query is QueryExpression
                    && ((QueryExpression)((RetrieveMultipleRequest)request).Query).EntityName == logicalName)))
                .Throws(exception);
            this.Service
                .Setup(o => o.RetrieveMultiple(It.Is<QueryBase>(query => query is QueryExpression && ((QueryExpression)query).EntityName == logicalName)))
                .Throws(exception);
        }

        // The legacy processor reported through the tracing service, in the form "<source>: <severity>: <message>".
        private void AssertTracedOnce(Severity severity, string text)
        {
            var prefix = "ProcessINSASBMessage: " + severity + ": ";
            Assert.Single(this.Runtime.Tracing.Messages, message => message.StartsWith(prefix, StringComparison.Ordinal) && message.Contains(text));
        }

        private static string ToJsonValue(string value)
        {
            return value == null ? "null" : $"\"{value}\"";
        }

        private string BuildMessageWithMinimalTradeLineItem(string identifier, string scientificName, string commonName)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    {{
                      ""includedTradeLineItem"": [
                        {{
                          ""scientificName"": ""{scientificName}"",
                          ""commonName"": ""{commonName}""
                        }}
                      ]
                    }}
                  ]
                }}
              }}
            }}";
        }

        private string BuildMessageWithIncludedTradeLineItems(string identifier, int aggregateVersion, string statusCode)
        {
            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""{statusCode}"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    {{
                      ""includedTradeLineItem"": [
                        {{
                          ""applicableClassification"": [
                            {{
                              ""classCode"": {{ ""value"": ""01012100"" }}
                            }}
                          ],
                          ""description"": [""Dog"", ""Mammal""],
                          ""scientificName"": ""Canis lupus"",
                          ""commonName"": ""Dog"",
                          ""physicalReferencedLogisticsPackage"": [
                            {{ ""itemQuantity"": 3 }}
                          ],
                          ""specifiedLineTradeDelivery"": [
                            {{
                              ""productUnitQuantity"": {{
                                ""content"": 12
                              }}
                            }}
                          ]
                        }},
                        {{
                          ""applicableClassification"": [
                            {{
                              ""classCode"": {{ ""value"": ""01061900"" }}
                            }}
                          ],
                          ""description"": [""Cat""],
                          ""scientificName"": ""Felis catus"",
                          ""commonName"": ""Cat"",
                          ""physicalReferencedLogisticsPackage"": [
                            {{ ""itemQuantity"": 1 }}
                          ],
                          ""specifiedLineTradeDelivery"": [
                            {{
                              ""productUnitQuantity"": {{
                                ""content"": 5
                              }}
                            }}
                          ]
                        }}
                      ]
                    }}
                  ]
                }}
              }}
            }}";
        }

        private defraimp_ImporterNotification CaptureCreatedEntity(string message)
        {
            this.Service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            defraimp_ImporterNotification created = null;
            this.Service
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = (defraimp_ImporterNotification)e)
                .Returns(Guid.NewGuid());

            this.Upsert(message);

            Assert.NotNull(created);
            return created;
        }
    }
}
