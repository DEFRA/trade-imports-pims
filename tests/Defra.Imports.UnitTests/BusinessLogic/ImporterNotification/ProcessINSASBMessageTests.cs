namespace Defra.Imports.UnitTests.BusinessLogic.ImporterNotification
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.BusinessLogic.Extensions;
    using Defra.Imports.BusinessLogic.ImporterNotification;
    using Defra.Imports.BusinessLogic.ImporterNotification.JsonFormatterClassObjects.INSObject;
    using Defra.Imports.BusinessLogic.Logging;
    using Defra.Imports.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    /// <summary>
    /// Unit tests for <see cref="ProcessINSASBMessage"/>.
    /// </summary>
    public class ProcessINSASBMessageTests
    {
        private const string FullInstanceJson = @"{
            ""name"": ""Rex"",
            ""identifier"": [ { ""typeCode"": ""microchip"", ""content"": ""123456"" }, null, { ""typeCode"": ""passport"", ""content"": ""P-9"" } ],
            ""permanentLocation"": {
              ""postalAddress"": { ""lineOne"": ""1 Road"", ""lineTwo"": ""Area"", ""cityName"": ""Paris"", ""countrySubDivisionName"": ""IDF"", ""postcodeCode"": ""75001"", ""countryId"": ""FR"" },
              ""definedContact"": [ { ""emailURIUniversalCommunication"": ""a@b.com"", ""telephoneUniversalCommunication"": ""0123"" } ]
            }
          }";

        private readonly Mock<IOrganizationService> orgSvcMock;
        private readonly Mock<ILogWriter> loggerMock;
        private readonly ProcessINSASBMessage sut;

        /// <summary>
        /// Initializes a new instance of the <see cref="ProcessINSASBMessageTests"/> class.
        /// </summary>
        public ProcessINSASBMessageTests()
        {
            this.orgSvcMock = new Mock<IOrganizationService>();
            this.loggerMock = new Mock<ILogWriter>();
            this.sut = new ProcessINSASBMessage(this.orgSvcMock.Object, this.loggerMock.Object);

            // Default: country lookups return empty collection
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection());

            // Default: commodity complement lookups return empty collection (no existing complements to delete)
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_commoditycomplement.EntityLogicalName)))
                .Returns(new EntityCollection());

            // Default: schema version environment variable default value is 1.0, matching the
            // metadata.schemaVersion set on test-built messages, so existing tests exercise the create/update logic.
            // Tests that specifically target IsSchemaVersionCurrent configure their own values.
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == EnvironmentVariableDefinition.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { new EnvironmentVariableDefinition { Id = Guid.NewGuid(), DefaultValue = "1.0" } }));
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when given invalid JSON.
        /// </summary>
        [Fact]
        [Trait("Category", "Deserialization")]
        public void UpsertImporterNotification_WithInvalidJson_LogsErrorAndThrows()
        {
            // Act
            var ex = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification("not valid json {{{{"));

            // Assert
            Assert.Contains("Error deserializing message", ex.Message);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("Error deserializing message"))),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when the message is null.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithNullMessage_ReturnsFalseAndLogsError()
        {
            // Act
            var result = this.sut.UpsertImporterNotification(null);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("service bus message is null or empty", result.Item3);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("service bus message is null or empty"))),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification returns false and logs an error when the message is whitespace.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithWhitespaceMessage_ReturnsFalseAndLogsError()
        {
            // Act
            var result = this.sut.UpsertImporterNotification("   ");

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("service bus message is null or empty", result.Item3);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("service bus message is null or empty"))),
                Times.Once);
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
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("error", result.Item2);
            Assert.Contains("data.exchangedDocument.identifier", result.Item3);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("data.exchangedDocument.identifier"))),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification does not process a message when metadata.schemaVersion
        /// does not match the currently configured schema version.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithSchemaVersionMismatch_ReturnsFalseWithVersionAndLogsInfo()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == EnvironmentVariableDefinition.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity>
                {
                    new EnvironmentVariableDefinition
                    {
                        Id = Guid.NewGuid(),
                        DefaultValue = "2.0",
                    },
                }));

            const string message = @"{
              ""aggregateVersion"": 1,
              ""metadata"": { ""schemaVersion"": ""1.0"" },
              ""data"": {
                ""exchangedDocument"": {
                  ""identifier"": ""INS-SCHEMA-001"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }
              }
            }";

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("version", result.Item2);
            Assert.Contains("message schema version '1.0' does not match current schema version", result.Item3);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Info,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("message schema version '1.0' does not match current schema version"))),
                Times.Once);

            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification does not process a message when the schema version
        /// environment variable definition cannot be found.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenSchemaVersionDefinitionIsMissing_ReturnsFalseWithVersionAndLogsInfo()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == EnvironmentVariableDefinition.EntityLogicalName)))
                .Returns(new EntityCollection());

            var message = BuildMessage("INS-SCHEMA-002", 1, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("version", result.Item2);
            Assert.Contains("does not match current schema version", result.Item3);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Info,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("does not match current schema version"))),
                Times.Once);

            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that IsSchemaVersionCurrent uses the environment variable default value when no
        /// environment variable value override is present.
        /// </summary>
        [Fact]
        public void IsSchemaVersionCurrent_WhenOverrideIsMissing_UsesDefaultValue()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == EnvironmentVariableDefinition.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity>
                {
                    new EnvironmentVariableDefinition
                    {
                        Id = Guid.NewGuid(),
                        DefaultValue = "1.0",
                    },
                }));

            var insObject = BuildInsObjectWithSchemaVersion("INS-SCHEMA-003", "1.0");

            // Act
            var isCurrent = this.sut.IsSchemaVersionCurrent(insObject);

            // Assert
            Assert.True(isCurrent);
        }

        /// <summary>
        /// Tests that IsSchemaVersionCurrent prefers the environment variable value override
        /// over the environment variable default value when both are available.
        /// </summary>
        [Fact]
        public void IsSchemaVersionCurrent_WhenOverrideExists_PrefersOverrideOverDefault()
        {
            // Arrange
            var definition = new EnvironmentVariableDefinition
            {
                Id = Guid.NewGuid(),
                DefaultValue = "1.0",
            };
            definition["envvarvalue." + EnvironmentVariableValue.Fields.Value] =
                new AliasedValue(EnvironmentVariableValue.EntityLogicalName, EnvironmentVariableValue.Fields.Value, "2.0");

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == EnvironmentVariableDefinition.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { definition }));

            var insObject = BuildInsObjectWithSchemaVersion("INS-SCHEMA-004", "1.0");

            // Act
            var isCurrent = this.sut.IsSchemaVersionCurrent(insObject);

            // Assert
            Assert.False(isCurrent);
        }

        /// <summary>
        /// Tests that IsSchemaVersionCurrent queries the environment variable definition using the INS version schema name.
        /// </summary>
        [Fact]
        public void IsSchemaVersionCurrent_QueriesInsVersionEnvironmentVariable()
        {
            // Arrange
            this.SetupEnvironmentVariable("defraimp_INSVersionNumber", "1.0", null);
            var insObject = BuildInsObjectWithSchemaVersion("INS-SCHEMA-005", "1.0");

            // Act
            var isCurrent = this.sut.IsSchemaVersionCurrent(insObject);

            // Assert
            Assert.True(isCurrent);
            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => IsEnvironmentVariableQuery(qe, "defraimp_INSVersionNumber"))),
                Times.Once);
        }

        /// <summary>
        /// Tests that a newly created record is owned by the EU Imports team when the environment variable
        /// holds the id of an existing team.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenEuImportsTeamExists_SetsOwnerToTeamOnCreate()
        {
            // Arrange
            var teamId = Guid.NewGuid();
            this.SetupNoExistingNotification();
            this.SetupEnvironmentVariable("defraimp_EUImportsTeam", teamId.ToString(), null);
            this.SetupTeam(teamId);

            // Act
            var result = this.sut.UpsertImporterNotification(BuildMessage("INS-OWNER-001", 1, "SUBMITTED"));

            // Assert
            Assert.True(result.Item1);
            this.orgSvcMock.Verify(
                o => o.Create(It.Is<Entity>(e =>
                    e.LogicalName == defraimp_ImporterNotification.EntityLogicalName
                    && e.GetAttributeValue<EntityReference>("ownerid") != null
                    && e.GetAttributeValue<EntityReference>("ownerid").LogicalName == Team.EntityLogicalName
                    && e.GetAttributeValue<EntityReference>("ownerid").Id == teamId)),
                Times.Once);
        }

        /// <summary>
        /// Tests that the environment variable override value is used in preference to the default value
        /// when resolving the EU Imports team.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenEuImportsTeamOverrideExists_UsesOverrideTeamId()
        {
            // Arrange
            var defaultTeamId = Guid.NewGuid();
            var overrideTeamId = Guid.NewGuid();
            this.SetupNoExistingNotification();
            this.SetupEnvironmentVariable("defraimp_EUImportsTeam", defaultTeamId.ToString(), overrideTeamId.ToString());
            this.SetupTeam(overrideTeamId);

            // Act
            var result = this.sut.UpsertImporterNotification(BuildMessage("INS-OWNER-002", 1, "SUBMITTED"));

            // Assert
            Assert.True(result.Item1);
            this.orgSvcMock.Verify(
                o => o.Create(It.Is<Entity>(e =>
                    e.GetAttributeValue<EntityReference>("ownerid") != null
                    && e.GetAttributeValue<EntityReference>("ownerid").Id == overrideTeamId)),
                Times.Once);
        }

        /// <summary>
        /// Tests that the owner is not set when the EU Imports team environment variable definition does not exist.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenEuImportsTeamDefinitionMissing_DoesNotSetOwner()
        {
            // Arrange
            this.SetupNoExistingNotification();
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => IsEnvironmentVariableQuery(qe, "defraimp_EUImportsTeam"))))
                .Returns(new EntityCollection());

            // Act
            var result = this.sut.UpsertImporterNotification(BuildMessage("INS-OWNER-003", 1, "SUBMITTED"));

            // Assert
            Assert.True(result.Item1);
            this.orgSvcMock.Verify(
                o => o.Create(It.Is<Entity>(e => e.GetAttributeValue<EntityReference>("ownerid") == null)),
                Times.Once);
            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == Team.EntityLogicalName)),
                Times.Never);
        }

        /// <summary>
        /// Tests that the owner is not set when the EU Imports team environment variable is not a valid GUID.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenEuImportsTeamValueIsNotGuid_DoesNotSetOwner()
        {
            // Arrange
            this.SetupNoExistingNotification();
            this.SetupEnvironmentVariable("defraimp_EUImportsTeam", "not-a-guid", null);

            // Act
            var result = this.sut.UpsertImporterNotification(BuildMessage("INS-OWNER-004", 1, "SUBMITTED"));

            // Assert
            Assert.True(result.Item1);
            this.orgSvcMock.Verify(
                o => o.Create(It.Is<Entity>(e => e.GetAttributeValue<EntityReference>("ownerid") == null)),
                Times.Once);
            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == Team.EntityLogicalName)),
                Times.Never);
        }

        /// <summary>
        /// Tests that the owner is not set when no team matches the id held in the environment variable.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenEuImportsTeamNotFound_DoesNotSetOwner()
        {
            // Arrange
            this.SetupNoExistingNotification();
            this.SetupEnvironmentVariable("defraimp_EUImportsTeam", Guid.NewGuid().ToString(), null);
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == Team.EntityLogicalName)))
                .Returns(new EntityCollection());

            // Act
            var result = this.sut.UpsertImporterNotification(BuildMessage("INS-OWNER-005", 1, "SUBMITTED"));

            // Assert
            Assert.True(result.Item1);
            this.orgSvcMock.Verify(
                o => o.Create(It.Is<Entity>(e => e.GetAttributeValue<EntityReference>("ownerid") == null)),
                Times.Once);
        }

        /// <summary>
        /// Tests that the EU Imports team is not looked up when the notification is in Draft status and is not created.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenStatusDraft_DoesNotLookUpEuImportsTeam()
        {
            // Arrange
            this.SetupNoExistingNotification();
            this.SetupEnvironmentVariable("defraimp_EUImportsTeam", Guid.NewGuid().ToString(), null);

            // Act
            var result = this.sut.UpsertImporterNotification(BuildMessage("INS-OWNER-006", 1, "DRAFT"));

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("draft", result.Item2);
            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => IsEnvironmentVariableQuery(qe, "defraimp_EUImportsTeam"))),
                Times.Never);
            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == Team.EntityLogicalName)),
                Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification creates a new record when no existing record is found and the status is SUBMITTED.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenNoExistingRecordAndStatusSubmitted_CreatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessage("INS-001", 1, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("INS-001", result.Item3);
            Assert.Contains("created successfully", result.Item3);

            this.orgSvcMock.Verify(
                o => o.Create(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);

            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification creates a new record when no existing record is found and the status is AMEND.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenNoExistingRecordAndStatusAmend_CreatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessage("INS-002", 1, "AMEND");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("created successfully", result.Item3);

            this.orgSvcMock.Verify(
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
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            var message = BuildMessage("INS-003", 1, "DRAFT");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("draft", result.Item2);
            Assert.Contains("Draft status", result.Item3);

            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification creates a new record when no existing record is found and the status is DELETED.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenNoExistingRecordAndStatusDeleted_CreatesRecordAndReturnsTrueWithSuccessMessage()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessage("INS-004", 1, "DELETED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("created successfully", result.Item3);

            this.orgSvcMock.Verify(
                o => o.Create(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification logs an error and throws when the notification status code is unsupported.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenUnsupportedStatusCode_LogsErrorAndThrows()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            var message = BuildMessage("INS-005", 1, "UNKNOWN_STATUS");

            // Act
            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(message));

            // Assert
            Assert.Contains("Error processing Importer Notification", exception.Message);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("Error processing Importer Notification"))),
                Times.Once);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification updates an existing record when the incoming version is higher.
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var message = BuildMessage("INS-010", 2, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("INS-010", result.Item3);
            Assert.Contains("updated successfully", result.Item3);

            this.orgSvcMock.Verify(
                o => o.Update(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)),
                Times.Once);

            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var message = BuildMessage("INS-011", 3, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);
            Assert.Contains("INS-011", result.Item3);

            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var message = BuildMessage("INS-012", 4, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);

            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var message = BuildMessageWithStatusChanges("INS-020", 1, "SUBMITTED", "2024-06-01 12:00:00");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
            Assert.Contains("INS-020", result.Item3);
            Assert.Contains("updated successfully", result.Item3);

            this.orgSvcMock.Verify(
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var message = BuildMessageWithStatusChanges("INS-021", 1, "SUBMITTED", "2024-01-01 08:00:00");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);
            Assert.Contains("last updated date", result.Item3);

            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var message = BuildMessage("INS-022", 1, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.False(result.Item1);
            Assert.Equal("noUpdate", result.Item2);
            Assert.Contains("No update needed", result.Item3);
            Assert.Contains("no status change found", result.Item3);

            this.orgSvcMock.Verify(o => o.Update(It.IsAny<Entity>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Create(It.IsAny<Entity>()), Times.Never);
        }

        /// <summary>
        /// Tests that UpsertImporterNotification logs an error and throws when the organization service throws an exception during retrieval.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WhenOrgServiceThrowsOnRetrieve_LogsErrorAndThrows()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Throws(new InvalidOperationException("CRM unavailable"));

            var message = BuildMessage("INS-099", 1, "SUBMITTED");

            // Act
            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(message));

            // Assert
            Assert.Contains("Error processing Importer Notification", exception.Message);
            Assert.Contains("CRM unavailable", exception.Message);

            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("Error processing Importer Notification"))),
                Times.Once);
        }

        /// <summary>
        /// Tests that FormatAddress returns a single comma-delimited string when all parts are provided.
        /// </summary>
        [Fact]
        public void FormatAddress_WithAllParts_ReturnsSingleCommaDelimitedString()
        {
            // Act
            var result = this.sut.FormatAddress("1 High Street", "Flat 2", "London", "SW1A 1AA");

            // Assert
            Assert.Equal("1 High Street, Flat 2, London, SW1A 1AA", result);
        }

        /// <summary>
        /// Tests that FormatAddress excludes null or empty parts from the resulting string.
        /// </summary>
        [Fact]
        public void FormatAddress_WithNullAndEmptyParts_ExcludesBlankParts()
        {
            // Act
            var result = this.sut.FormatAddress("1 High Street", string.Empty, "London", null);

            // Assert
            Assert.Equal("1 High Street, London", result);
        }

        /// <summary>
        /// Tests that FormatAddress returns an empty string when all parts are null.
        /// </summary>
        [Fact]
        public void FormatAddress_WithAllNullParts_ReturnsEmptyString()
        {
            // Act
            var result = this.sut.FormatAddress(null, null, null, null);

            // Assert
            Assert.Equal(string.Empty, result);
        }

        /// <summary>
        /// Tests that IsSameAddress returns true when both addresses are null.
        /// </summary>
        [Fact]
        public void IsSameAddress_BothNull_ReturnsTrue()
        {
            // Act
            var result = this.sut.IsSameAddress(null, null);

            // Assert
            Assert.True(result);
        }

        /// <summary>
        /// Tests that IsSameAddress returns false when the first address is null and the second is populated.
        /// </summary>
        [Fact]
        public void IsSameAddress_FirstAddressNullSecondPopulated_ReturnsFalse()
        {
            // Arrange
            var address = BuildPostalAddress("1 High Street", null, "London", "SW1A 1AA", "GB");

            // Act
            var result = this.sut.IsSameAddress(null, address);

            // Assert
            Assert.False(result);
        }

        /// <summary>
        /// Tests that IsSameAddress returns false when the second address is null and the first is populated.
        /// </summary>
        [Fact]
        public void IsSameAddress_SecondAddressNullFirstPopulated_ReturnsFalse()
        {
            // Arrange
            var address = BuildPostalAddress("1 High Street", null, "London", "SW1A 1AA", "GB");

            // Act
            var result = this.sut.IsSameAddress(address, null);

            // Assert
            Assert.False(result);
        }

        /// <summary>
        /// Tests that IsSameAddress returns true when both addresses are identical in all fields.
        /// </summary>
        [Fact]
        public void IsSameAddress_IdenticalAddresses_ReturnsTrue()
        {
            // Arrange
            var address1 = BuildPostalAddress("1 High Street", "Flat 2", "London", "SW1A 1AA", "GB");
            var address2 = BuildPostalAddress("1 High Street", "Flat 2", "London", "SW1A 1AA", "GB");

            // Act
            var result = this.sut.IsSameAddress(address1, address2);

            // Assert
            Assert.True(result);
        }

        /// <summary>
        /// Tests that IsSameAddress returns false when the addresses have different postcodes.
        /// </summary>
        [Fact]
        public void IsSameAddress_AddressesWithDifferentPostcode_ReturnsFalse()
        {
            // Arrange
            var address1 = BuildPostalAddress("1 High Street", null, "London", "SW1A 1AA", "GB");
            var address2 = BuildPostalAddress("1 High Street", null, "London", "EC1A 1BB", "GB");

            // Act
            var result = this.sut.IsSameAddress(address1, address2);

            // Assert
            Assert.False(result);
        }

        /// <summary>
        /// Tests that IsSameAddress returns false when the addresses have different countries.
        /// </summary>
        [Fact]
        public void IsSameAddress_AddressesWithDifferentCountry_ReturnsFalse()
        {
            // Arrange
            var address1 = BuildPostalAddress("1 High Street", null, "London", "SW1A 1AA", "GB");
            var address2 = BuildPostalAddress("1 High Street", null, "London", "SW1A 1AA", "FR");

            // Act
            var result = this.sut.IsSameAddress(address1, address2);

            // Assert
            Assert.False(result);
        }

        /// <summary>
        /// Tests that IsSameAddress returns true when the addresses are identical but have different casing in their fields.
        /// </summary>
        [Fact]
        public void IsSameAddress_IdenticalAddressesDifferentCasing_ReturnsTrue()
        {
            // Arrange
            var address1 = BuildPostalAddress("1 high street", null, "LONDON", "sw1a 1aa", "gb");
            var address2 = BuildPostalAddress("1 HIGH STREET", null, "london", "SW1A 1AA", "GB");

            // Act
            var result = this.sut.IsSameAddress(address1, address2);

            // Assert
            Assert.True(result);
        }

        // ── AddIfNotNull / CollectCountryCodesFromInsObject / BuildCountryQuery / BuildCountryDictionary ──

        /// <summary>
        /// Tests that GetCountriesFromInsObject returns an empty dictionary when no country codes are present in the message.
        /// </summary>
        [Fact]
        public void GetCountriesFromInsObject_WithNoCountryCodes_ReturnsEmptyDictionary()
        {
            // Arrange — message has no postal addresses, so no country codes are collected (AddIfNotNull skips nulls)
            var insObject = BuildInsObject("INS-100", 1, "SUBMITTED");

            // Act
            var result = this.sut.GetCountriesFromInsObject(insObject);

            // Assert
            Assert.Empty(result);
            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)),
                Times.Never);
        }

        /// <summary>
        /// Tests that GetCountriesFromInsObject builds a query and returns a dictionary keyed by ISO code
        /// when country codes are present (exercises BuildCountryQuery and BuildCountryDictionary).
        /// </summary>
        [Fact]
        public void GetCountriesFromInsObject_WithCountryCodes_QueriesDataverseAndReturnsDictionary()
        {
            // Arrange — provide a country code via the issuer postal address
            var gbCountry = new defra_country { defra_isocodealpha2 = "GB" };
            gbCountry.Id = Guid.NewGuid();

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { gbCountry }));

            var insObject = BuildInsObjectWithIssuerCountry("INS-101", 1, "SUBMITTED", "GB");

            // Act
            var result = this.sut.GetCountriesFromInsObject(insObject);

            // Assert
            Assert.True(result.ContainsKey("GB"));
            Assert.Equal(gbCountry.Id, result["GB"].Id);

            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe =>
                    qe.EntityName == defra_country.EntityLogicalName &&
                    qe.Criteria.Conditions.Count > 0)),
                Times.Once);
        }

        /// <summary>
        /// Tests that GetCountriesFromInsObject logs a warning for each country code not found in Dataverse
        /// (exercises the missing-country loop in BuildCountryDictionary).
        /// </summary>
        [Fact]
        public void GetCountriesFromInsObject_WithMissingCountry_LogsWarning()
        {
            // Arrange — Dataverse returns nothing for the requested country
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection());

            var insObject = BuildInsObjectWithIssuerCountry("INS-102", 1, "SUBMITTED", "ZZ");

            // Act
            this.sut.GetCountriesFromInsObject(insObject);

            // Assert
            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Warning,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("ZZ"))),
                Times.Once);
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
        /// Tests that ApplyTransporterDetails sets the transporter type to a comma delimited list when several party type codes are received.
        /// </summary>
        [Fact]
        public void ApplyTransporterDetails_WithMultiplePartyTypeCodes_SetsCommaDelimitedTransporterType()
        {
            // Arrange
            var message = BuildMessageWithCarrier(
                "INS-282",
                name: "FastFreight",
                carrierIdentifier: "FF-99",
                line1: "6 Carrier Way",
                city: "Dover",
                postcode: "CT16 1AA",
                country: "GB",
                partyTypeCode: "CT1")
                .Replace("[{ \"value\": \"CT1\" }]", "[{ \"value\": \"CT1\" }, { \"value\": \"CT2\" }, { \"value\": \"CT3\" }]");

            // Act
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("CT1,CT2,CT3", created.defraimp_transportertype);
        }

        /// <summary>
        /// Tests that ApplyTransporterDetails truncates the transporter type to 100 characters when the delimited party type codes are longer.
        /// </summary>
        [Fact]
        public void ApplyTransporterDetails_WithPartyTypeCodesExceeding100Characters_TruncatesTransporterTypeTo100Characters()
        {
            // Arrange
            var codes = Enumerable.Range(100, 30).Select(i => "CT" + i).ToArray();
            var values = string.Join(", ", codes.Select(c => "{ \"value\": \"" + c + "\" }"));
            var message = BuildMessageWithCarrier(
                "INS-283",
                name: "FastFreight",
                carrierIdentifier: "FF-99",
                line1: "6 Carrier Way",
                city: "Dover",
                postcode: "CT16 1AA",
                country: "GB",
                partyTypeCode: "CT1")
                .Replace("[{ \"value\": \"CT1\" }]", "[" + values + "]");

            // Act
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal(100, created.defraimp_transportertype.Length);
            Assert.Equal(string.Join(",", codes).Substring(0, 100), created.defraimp_transportertype);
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
        /// Tests that one commodity complement is attached per included trade line item
        /// via the created notification's RelatedEntities, and that mapped fields are populated correctly.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WhenTradeLineItemsExist_AttachesCommodityComplementsWithMappedFieldsViaRelatedEntities()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = this.BuildMessageWithIncludedTradeLineItems("INS-CC-001", 1, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);

            var complements = GetAttachedCommodityComplements(created);
            Assert.Equal(2, complements.Count);

            var first = complements[0];
            Assert.Null(first.defraimp_ImporterNotificationId);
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

            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_commoditycomplement.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity>
                {
                    new defraimp_commoditycomplement { Id = commodityId1 },
                    new defraimp_commoditycomplement { Id = commodityId2 },
                }));

            var message = BuildMessage("INS-DEL-001", 2, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);

            this.orgSvcMock.Verify(o => o.Update(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)), Times.Once);
            this.orgSvcMock.Verify(o => o.Delete(defraimp_commoditycomplement.EntityLogicalName, commodityId1), Times.Once);
            this.orgSvcMock.Verify(o => o.Delete(defraimp_commoditycomplement.EntityLogicalName, commodityId2), Times.Once);
            this.orgSvcMock.Verify(o => o.Delete(defraimp_commoditycomplement.EntityLogicalName, It.IsAny<Guid>()), Times.Exactly(2));
        }

        /// <summary>
        /// Tests that ApplyConsignmentItemDetails creates commodity complements via one ExecuteMultiple call per
        /// consignment item with trade line items, skipping null consignment items, items with missing or empty
        /// trade line items, and null line items.
        /// </summary>
        [Fact]
        public void ApplyConsignmentItemDetails_WhenUpdatingWithMixedItems_CreatesComplementsPerConsignmentItemAndSkipsInvalidEntries()
        {
            // Arrange
            var existingId = Guid.NewGuid();
            var executedRequests = this.SetupExistingNotificationForUpdate(existingId, "INS-UPD-001");

            var message = BuildUpdateMessageWithConsignmentItems(
                "INS-UPD-001",
                @"null,{ },{ ""includedTradeLineItem"": [] },{ ""includedTradeLineItem"": [ null, { ""scientificName"": ""Canis lupus"" }, { ""scientificName"": ""Felis catus"" } ] },{ ""includedTradeLineItem"": [ { ""scientificName"": ""Bos taurus"" } ] }");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal(3, executedRequests.Count);
            Assert.Equal("Canis lupus", executedRequests[0].defraimp_name);
            Assert.Equal("Felis catus", executedRequests[1].defraimp_name);
            Assert.Equal("Bos taurus", executedRequests[2].defraimp_name);

            foreach (var complement in executedRequests)
            {
                Assert.NotNull(complement.defraimp_ImporterNotificationId);
                Assert.Equal(existingId, complement.defraimp_ImporterNotificationId.Id);
            }
        }

        /// <summary>
        /// Tests that ExecuteMultiple logs an error containing only the messages of faulted responses
        /// and throws when the ExecuteMultiple response is faulted.
        /// </summary>
        [Fact]
        public void ExecuteMultiple_WhenResponseIsFaulted_LogsErrorWithFaultMessagesAndThrows()
        {
            // Arrange
            var existingId = Guid.NewGuid();
            this.SetupExistingNotificationForUpdate(existingId, "INS-FAULT-001");

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_commoditycomplement.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity>
                {
                    new defraimp_commoditycomplement { Id = Guid.NewGuid() },
                }));

            this.orgSvcMock
                .Setup(o => o.Delete(It.IsAny<string>(), It.IsAny<Guid>()))
                .Throws(new InvalidOperationException("Delete failed"));

            var message = BuildMessage("INS-FAULT-001", 2, "SUBMITTED");

            // Act
            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(message));

            // Assert
            Assert.Contains("Error deleting Commodity Complement", exception.Message);
        }

        /// <summary>
        /// Tests that ExecuteMultiple does not log an error when the ExecuteMultiple response is not faulted.
        /// </summary>
        [Fact]
        public void ExecuteMultiple_WhenResponseIsNotFaulted_DoesNotLogError()
        {
            // Arrange
            this.SetupExistingNotificationForUpdate(Guid.NewGuid(), "INS-FAULT-002");

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_commoditycomplement.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity>
                {
                    new defraimp_commoditycomplement { Id = Guid.NewGuid() },
                }));

            var message = BuildMessage("INS-FAULT-002", 2, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);

            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
            this.orgSvcMock.Verify(o => o.Delete(defraimp_commoditycomplement.EntityLogicalName, It.IsAny<Guid>()), Times.Once);
        }

        /// <summary>
        /// Tests that ApplyConsignmentItemDetails does not call ExecuteMultiple when the consignment items
        /// are null, empty, null entries, lack trade line items, or only contain null line items.
        /// </summary>
        /// <param name="consignmentItemsJson">Content of the includedConsignmentItem array.</param>
        [Theory]
        [InlineData("")]
        [InlineData("null")]
        [InlineData("{ }")]
        [InlineData("{ \"includedTradeLineItem\": [] }")]
        [InlineData("{ \"includedTradeLineItem\": [ null, null ] }")]
        public void ApplyConsignmentItemDetails_WhenUpdatingWithNoUsableLineItems_DoesNotCallExecuteMultiple(string consignmentItemsJson)
        {
            // Arrange
            var executedRequests = this.SetupExistingNotificationForUpdate(Guid.NewGuid(), "INS-UPD-002");
            var message = BuildUpdateMessageWithConsignmentItems("INS-UPD-002", consignmentItemsJson);

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Empty(executedRequests);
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
        public void AttachConsignmentItemDetails_WhenTradeLineItemHasNoOptionalData_AttachesCommodityComplementWithNullFields()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = this.BuildMessageWithMinimalTradeLineItem("INS-CC-002", "Loris tardigradus", "Slow Loris");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);

            var complement = GetAttachedCommodityComplements(created).Single();

            Assert.Null(complement.defraimp_NumberofAnimals);
            Assert.Null(complement.defraimp_NumberofPackages);
            Assert.Null(complement.defraimp_commodityid);
            Assert.Null(complement.defraimp_commoditydescription);
            Assert.Equal("Loris tardigradus", complement.defraimp_name);
            Assert.Equal("Loris tardigradus", complement.defraimp_speciesname);
            Assert.Equal("Slow Loris", complement.defraimp_speciescommonname);
        }

        /// <summary>
        /// Tests that AttachConsignmentItemDetails does not attach any commodity complements
        /// (no RelatedEntities entry is added) when there are no included consignment items
        /// on the specified consignment.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WithNoIncludedConsignmentItems_DoesNotAttachAnyComplements()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = BuildMessageWithEmptyConsignment("INS-CC-004", 1, "SUBMITTED");

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);
            Assert.Empty(GetAttachedCommodityComplements(created));
            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that AttachConsignmentItemDetails combines trade line items from multiple
        /// included consignment items into a single RelatedEntities entry (one relationship key,
        /// one EntityCollection containing all complements) rather than attaching separately per item.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WithMultipleConsignmentItems_CombinesComplementsIntoSingleRelatedEntitiesEntry()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);

            // Exactly one relationship entry should exist in RelatedEntities, containing both complements.
            Assert.Single(created.RelatedEntities);
            var complements = GetAttachedCommodityComplements(created);

            Assert.Equal(2, complements.Count);
            Assert.Contains(complements, c => c.defraimp_name == "Canis lupus");
            Assert.Contains(complements, c => c.defraimp_name == "Felis catus");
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
        /// Tests that AttachConsignmentItemDetails safely skips a null entry within the
        /// included consignment item array, still processing the remaining valid entries.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WithNullConsignmentItemInArray_SkipsNullEntry()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
              ""data"": {{""exchangedDocument"": {{ ""identifier"": ""INS-CC-006"",
                ""notificationStatusCode"": ""SUBMITTED"",
                ""versionId"": 1 }},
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
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);

            var complement = GetAttachedCommodityComplements(created).Single();
            Assert.Equal("Canis lupus", complement.defraimp_name);
        }

        /// <summary>
        /// Tests that AttachConsignmentItemDetails does not attach any commodity complements
        /// when the included trade line item array is empty.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WithNoTradeLineItems_DoesNotAttachAnyComplements()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""INS-CC-007"",
                ""notificationStatusCode"": ""SUBMITTED"",
                ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [
                    {{ ""includedTradeLineItem"": [] }}
                  ]
                }}
              }}
            }}";

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);
            Assert.Empty(GetAttachedCommodityComplements(created));
            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that AttachConsignmentItemDetails does not attach any commodity complements
        /// when includedTradeLineItem is absent (null) on a consignment item.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WithNullTradeLineItems_DoesNotAttachAnyComplements()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            const string message = @"{
              ""aggregateVersion"": 1,
              ""metadata"": { ""schemaVersion"": ""1.0"" },
              ""data"": {
                ""exchangedDocument"": { ""identifier"": ""INS-CC-010"",
                ""notificationStatusCode"": ""SUBMITTED"",
                ""versionId"": 1 },
                ""specifiedConsignment"": {
                  ""includedConsignmentItem"": [
                    { }
                  ]
                }
              }
            }";

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);
            Assert.Empty(GetAttachedCommodityComplements(created));
            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that AttachConsignmentItemDetails skips null entries within the included trade
        /// line item array, attaching a commodity complement only for the non-null entry.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WithNullTradeLineItemInArray_SkipsNullEntries()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""INS-CC-008"",
                ""notificationStatusCode"": ""SUBMITTED"",
                ""versionId"": 1 }},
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
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);

            var complement = GetAttachedCommodityComplements(created).Single();
            Assert.Equal("Loris tardigradus", complement.defraimp_name);
        }

        /// <summary>
        /// Tests that AttachConsignmentItemDetails does not attach any commodity complements
        /// when every entry in the included trade line item array is null.
        /// </summary>
        [Fact]
        public void AttachConsignmentItemDetails_WithOnlyNullTradeLineItems_DoesNotAttachAnyComplements()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = e)
                .Returns(Guid.NewGuid());

            var message = $@"{{
              ""aggregateVersion"": 1,
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""INS-CC-009"",
                ""notificationStatusCode"": ""SUBMITTED"",
                ""versionId"": 1 }},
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
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.NotNull(created);
            Assert.Empty(GetAttachedCommodityComplements(created));
            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that ApplyTradeLineItemDetails does not call ExecuteMultiple when the
        /// included trade line item array is empty.
        /// </summary>
        [Fact]
        public void ApplyTradeLineItemDetails_WithNoTradeLineItems_DoesNotCallExecuteMultiple()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            const string message = @"{
              ""aggregateVersion"": 1,
              ""metadata"": { ""schemaVersion"": ""1.0"" },
              ""data"": {
                ""exchangedDocument"": {
                  ""identifier"": ""INS-CC-007"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                },
                ""specifiedConsignment"": {
                  ""includedConsignmentItem"": [
                    { ""includedTradeLineItem"": [] }
                  ]
                }
              }
            }";

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
        }

        /// <summary>
        /// Tests that ApplyTradeLineItemDetails does not call ExecuteMultiple when every
        /// entry in the included trade line item array is null.
        /// </summary>
        [Fact]
        public void ApplyTradeLineItemDetails_WithOnlyNullTradeLineItems_DoesNotCallExecuteMultiple()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            const string message = @"{
              ""aggregateVersion"": 1,
              ""metadata"": { ""schemaVersion"": ""1.0"" },
              ""data"": {
                ""exchangedDocument"": {
                  ""identifier"": ""INS-CC-009"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                },
                ""specifiedConsignment"": {
                  ""includedConsignmentItem"": [
                    {
                      ""includedTradeLineItem"": [
                        null,
                        null
                      ]
                    }
                  ]
                }
              }
            }";

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            this.orgSvcMock.Verify(o => o.Execute(It.IsAny<ExecuteMultipleRequest>()), Times.Never);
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { frCountry }));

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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { gbCountry }));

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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { gbCountry }));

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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { frCountry }));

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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { frCountry }));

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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { frCountry }));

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

        /// <summary>
        /// Tests that ApplyTransporterDetails does not throw and does not set the transporter country lookup
        /// when the carrier's postal address country code is null, empty or whitespace.
        /// </summary>
        /// <param name="country">Country code under test.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ApplyTransporterDetails_WithNullOrEmptyCountry_DoesNotSetTransporterCountryId(string country)
        {
            // Arrange
            var message = BuildMessageWithCarrier(
                "INS-281",
                name: "FastFreight",
                carrierIdentifier: "FF-99",
                line1: "6 Carrier Way",
                city: "Dover",
                postcode: "CT16 1AA",
                country: country,
                partyTypeCode: "CT1");

            // Act
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Equal("FastFreight", created.defraimp_transportercompanyname);
            Assert.Null(created.defraimp_TransporterAddressCountryid);
        }

        /// <summary>
        /// Tests that a carrier postal address with no countryId property at all is processed successfully.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithCarrierAddressMissingCountryId_ReturnsSuccess()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = @"{ ""aggregateVersion"": 1, ""metadata"": { ""schemaVersion"": ""1.0"" }, ""data"": {
                ""exchangedDocument"": { ""identifier"": ""INS-282"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 },
                ""specifiedConsignment"": { ""carrier"": { ""name"": ""Lough Neagh"", ""postalAddress"": { ""lineOne"": ""4 Shore Road"", ""cityName"": ""Antrim"" } } } } }";

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
        }

        /// <summary>
        /// Tests that party country lookups are skipped, without error, when the country code is null or empty.
        /// </summary>
        /// <param name="partyProperty">Consignment party property name.</param>
        /// <param name="country">Country code under test.</param>
        [Theory]
        [InlineData("consigneeParty", null)]
        [InlineData("consigneeParty", "")]
        [InlineData("importer", null)]
        [InlineData("importer", "")]
        [InlineData("consignorParty", null)]
        [InlineData("consignorParty", "")]
        [InlineData("despatchParty", null)]
        [InlineData("despatchParty", "")]
        [InlineData("deliveryParty", null)]
        [InlineData("deliveryParty", "")]
        public void UpsertImporterNotification_WithPartyNullOrEmptyCountry_ReturnsSuccess(string partyProperty, string country)
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessageWithParty("INS-283", partyProperty, "Party", "1 Street", null, "Town", "AB1 2CD", country, null, null);

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
        }

        /// <summary>
        /// Tests that the issuer country lookup is skipped, without error, when the country code is null or empty.
        /// </summary>
        /// <param name="country">Country code under test.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void UpsertImporterNotification_WithIssuerNullOrEmptyCountry_ReturnsSuccessAndDoesNotSetCountry(string country)
        {
            // Arrange
            var message = BuildMessageWithIssuer("INS-284", 1, "SUBMITTED", "Issuer", "1 Street", null, "Town", "AB1 2CD", null, null, null, country);

            // Act
            var created = this.CaptureCreatedEntity(message);

            // Assert
            Assert.Null(created.defraimp_PersonResponsibleCountryId);
        }

        /// <summary>
        /// Tests that an empty origin country code is processed without error.
        /// </summary>
        [Fact]
        public void UpsertImporterNotification_WithEmptyOriginCountryCode_ReturnsSuccess()
        {
            // Arrange
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());

            var message = BuildMessageWithOriginCountry("INS-285", 1, "SUBMITTED", countryCode: string.Empty, regionIdentifier: null);

            // Act
            var result = this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.True(result.Item1);
            Assert.Equal("success", result.Item2);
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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { frCountry }));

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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { frCountry }));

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

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingNotification }));

            defraimp_ImporterNotification updated = null;
            this.orgSvcMock
                .Setup(o => o.Update(It.IsAny<Entity>()))
                .Callback<Entity>(e => updated = (defraimp_ImporterNotification)e);

            var message = BuildMessageWithStatusChangeActor("INS-361", 2, "SUBMITTED", "2024-02-02T10:00:00Z", "John Updater");

            // Act
            this.sut.UpsertImporterNotification(message);

            // Assert
            Assert.NotNull(updated);
            Assert.Equal("John Updater", updated.defraimp_lastupdatedbydisplayname);
        }

        /// <summary>
        /// Tests that animals and identifiers are created for each instance on create with mapped fields.
        /// </summary>
        [Fact]
        public void Create_WithAnimalInstances_AttachesAnimalsAndIdentifiers()
        {
            var countryId = Guid.NewGuid();
            var country = new defra_country { Id = countryId };
            country[defra_country.Fields.defra_isocodealpha2] = "FR";
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { country }));

            var message = BuildMessageWithAnimals("INS-AN-001", 1, FullInstanceJson + ", null");

            this.CaptureCreate(message, out var created);

            var complements = GetAttachedCommodityComplements(created);
            var complement = Assert.Single(complements);

            var animal = Assert.Single(GetAnimals(complement));
            Assert.Equal("Canis lupus", animal.defraimp_Name);
            Assert.Null(animal.defraimp_species);
            Assert.Equal(created.Id, animal.defraimp_importernotification.Id);
            Assert.Equal("1 Road", animal.defraimp_addressline1);
            Assert.Equal("Area", animal.defraimp_addressline2);
            Assert.Equal("Paris", animal.defraimp_city);
            Assert.Equal("IDF", animal.defraimp_county);
            Assert.Equal("75001", animal.defraimp_postcode);
            Assert.Equal("0123", animal.defraimp_telephone);
            Assert.Equal("a@b.com", animal.defraimp_email);
            Assert.Equal(countryId, animal.defraimp_country.Id);

            var identifiers = GetIdentifiers(animal);
            Assert.Equal(2, identifiers.Count);
            Assert.Equal("123456", identifiers[0].defraimp_value);
            Assert.Equal("P-9", identifiers[1].defraimp_value);
            Assert.Equal("microchip", identifiers[0].defraimp_Name);

            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)),
                Times.Once);
        }

        /// <summary>
        /// Tests that an unknown country leaves the animal country empty, identifier-only instances still create animals,
        /// and empty instances are skipped.
        /// </summary>
        [Fact]
        public void Create_WithIdentifierOnlyAndEmptyInstances_HandlesEachCase()
        {
            const string instances = @"{ ""identifier"": [ { ""content"": ""ABC"" } ] }, { }, { ""identifier"": [] },
                { ""permanentLocation"": { ""postalAddress"": { ""countryId"": ""ZZ"" } } }";
            var message = BuildMessageWithAnimals("INS-AN-002", 1, instances);

            this.CaptureCreate(message, out var created);

            var animals = GetAnimals(GetAttachedCommodityComplements(created).Single());
            Assert.Equal(2, animals.Count);
            Assert.Null(animals[0].defraimp_country);
            Assert.Null(animals[0].defraimp_addressline1);
            Assert.Null(animals[0].defraimp_telephone);
            Assert.Single(GetIdentifiers(animals[0]));
            Assert.Null(animals[1].defraimp_country);
            Assert.Empty(GetIdentifiers(animals[1]));
        }

        /// <summary>
        /// Tests that no animals are attached when the line item has no instances.
        /// </summary>
        [Fact]
        public void Create_WithoutInstances_AttachesNoAnimals()
        {
            var message = this.BuildMessageWithIncludedTradeLineItems("INS-AN-003", 1, "SUBMITTED");

            this.CaptureCreate(message, out var created);

            Assert.All(GetAttachedCommodityComplements(created), c => Assert.Empty(GetAnimals(c)));
        }

        /// <summary>
        /// Tests that animal permanent location country codes are included in the country query.
        /// </summary>
        [Fact]
        public void Create_WithAnimalCountry_QueriesCountryCode()
        {
            var message = BuildMessageWithAnimals("INS-AN-004", 1, FullInstanceJson);

            this.CaptureCreate(message, out var created);

            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe =>
                    qe.EntityName == defra_country.EntityLogicalName
                    && qe.Criteria.Conditions.Any(c => c.Values.Contains("FR")))),
                Times.Once);
        }

        /// <summary>
        /// Tests that on update the animals reference the complement and the notification, and countries are queried once.
        /// </summary>
        [Fact]
        public void Update_WithAnimalInstances_CreatesComplementsWithAnimalsAndQueriesCountriesOnce()
        {
            var existingId = Guid.NewGuid();
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = existingId,
                defraimp_ImporterNotificationId = existingId,
                defraimp_Name = "INS-AN-005",
                defraimp_AggregateVersion = 1,
            };

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var requests = new List<defraimp_commoditycomplement>();
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e =>
                {
                    if (e is defraimp_commoditycomplement c)
                    {
                        requests.Add(c);
                    }
                })
                .Returns(Guid.NewGuid());

            var result = this.sut.UpsertImporterNotification(BuildMessageWithAnimals("INS-AN-005", 2, FullInstanceJson));

            Assert.True(result.Item1);
            var complement = Assert.Single(requests);
            var animal = Assert.Single(GetAnimals(complement));
            Assert.Null(animal.defraimp_species);
            Assert.Equal(existingId, animal.defraimp_importernotification.Id);

            this.orgSvcMock.Verify(
                o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defra_country.EntityLogicalName)),
                Times.Once);
        }

        /// <summary>
        /// Tests that an update returns an error when deleting the existing commodity complements faults.
        /// </summary>
        [Fact]
        public void Update_WhenDeleteOfExistingConsignmentItemsFaults_LogsErrorAndThrows()
        {
            this.SetupExistingNotificationForUpdate(Guid.NewGuid(), "INS-FLT-001");
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_commoditycomplement.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { new defraimp_commoditycomplement { Id = Guid.NewGuid() } }));
            this.orgSvcMock
                .Setup(o => o.Delete(It.IsAny<string>(), It.IsAny<Guid>()))
                .Throws(new InvalidOperationException("Delete failed"));

            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(BuildMessageWithAnimals("INS-FLT-001", 2, FullInstanceJson)));

            Assert.Contains("Error deleting Commodity Complement", exception.Message);
            Assert.Contains("Delete failed", exception.Message);
        }

        /// <summary>
        /// Tests that an update returns an error when creating the new commodity complements faults.
        /// </summary>
        [Fact]
        public void Update_WhenCreateOfConsignmentItemsFaults_LogsErrorAndThrows()
        {
            this.SetupExistingNotificationForUpdate(Guid.NewGuid(), "INS-FLT-002");
            this.orgSvcMock
                .Setup(o => o.Create(It.Is<Entity>(e => e.LogicalName == defraimp_commoditycomplement.EntityLogicalName)))
                .Throws(new InvalidOperationException("Create failed"));

            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(BuildMessageWithAnimals("INS-FLT-002", 2, FullInstanceJson)));

            Assert.Contains("Error creating Commodity Complement", exception.Message);
            Assert.Contains("Create failed", exception.Message);
        }

        /// <summary>
        /// Tests that the last-updated-date update path throws when deleting existing complements faults.
        /// </summary>
        [Fact]
        public void UpdateByLastUpdatedDate_WhenDeleteFaults_Throws()
        {
            var existingId = Guid.NewGuid();
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = existingId,
                defraimp_ImporterNotificationId = existingId,
                defraimp_Name = "INS-FLT-003",
                defraimp_lastupdated = new DateTime(2000, 1, 1),
            };

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_commoditycomplement.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { new defraimp_commoditycomplement { Id = Guid.NewGuid() } }));
            this.orgSvcMock
                .Setup(o => o.Delete(It.IsAny<string>(), It.IsAny<Guid>()))
                .Throws(new InvalidOperationException("Delete failed"));

            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(BuildMessageWithStatusChanges("INS-FLT-003", 2, "SUBMITTED", "01/01/2025 10:00:00")));

            Assert.Contains("Delete failed", exception.Message);
        }

        /// <summary>
        /// Tests that creating a new importer notification logs an error and throws when the create faults.
        /// </summary>
        [Fact]
        public void Create_WhenCreateOfImporterNotificationFaults_LogsErrorAndThrows()
        {
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());
            this.orgSvcMock
                .Setup(o => o.Create(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)))
                .Throws(new InvalidOperationException("Create failed"));

            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(BuildMessage("INS-FLT-004", 1, "SUBMITTED")));

            Assert.Contains("Error creating Importer Notification with Name: INS-FLT-004", exception.Message);
            Assert.Contains("Create failed", exception.Message);
            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("Error creating Importer Notification with Name: INS-FLT-004"))),
                Times.AtLeastOnce);
        }

        /// <summary>
        /// Tests that updating an existing importer notification logs an error and throws when the update faults.
        /// </summary>
        [Fact]
        public void Update_WhenUpdateOfImporterNotificationFaults_LogsErrorAndThrows()
        {
            this.SetupExistingNotificationForUpdate(Guid.NewGuid(), "INS-FLT-005");
            this.orgSvcMock
                .Setup(o => o.Update(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)))
                .Throws(new InvalidOperationException("Update failed"));

            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(BuildMessageWithAnimals("INS-FLT-005", 2, FullInstanceJson)));

            Assert.Contains("Error updating Importer Notification with Name: INS-FLT-005", exception.Message);
            Assert.Contains("Update failed", exception.Message);
            this.loggerMock.Verify(
                l => l.Log(
                    Severity.Error,
                    nameof(ProcessINSASBMessage),
                    It.Is<string>(m => m.Contains("Error updating Importer Notification with Name: INS-FLT-005"))),
                Times.AtLeastOnce);
        }

        /// <summary>
        /// Tests that the last-updated-date update path throws when updating the importer notification faults.
        /// </summary>
        [Fact]
        public void UpdateByLastUpdatedDate_WhenUpdateFaults_LogsErrorAndThrows()
        {
            var existingId = Guid.NewGuid();
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = existingId,
                defraimp_ImporterNotificationId = existingId,
                defraimp_Name = "INS-FLT-006",
                defraimp_lastupdated = new DateTime(2000, 1, 1),
            };

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));
            this.orgSvcMock
                .Setup(o => o.Update(It.Is<Entity>(e => e.LogicalName == defraimp_ImporterNotification.EntityLogicalName)))
                .Throws(new InvalidOperationException("Update failed"));

            var exception = Assert.Throws<InvalidPluginExecutionException>(() => this.sut.UpsertImporterNotification(BuildMessageWithStatusChanges("INS-FLT-006", 2, "SUBMITTED", "01/01/2025 10:00:00")));

            Assert.Contains("Error updating Importer Notification with Name: INS-FLT-006", exception.Message);
            Assert.Contains("Update failed", exception.Message);
        }

        // ── Private helpers
        private static string BuildMessageWithAnimals(string identifier, int version, string instancesJson)
        {
            return $@"{{
              ""aggregateVersion"": {version},
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
              ""data"": {{
                ""exchangedDocument"": {{ ""identifier"": ""{identifier}"", ""notificationStatusCode"": ""SUBMITTED"", ""versionId"": 1 }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [ null, {{
                    ""includedTradeLineItem"": [ null, {{
                      ""scientificName"": ""Canis lupus"",
                      ""individualTradeProductInstance"": [ {instancesJson} ]
                    }} ]
                  }} ]
                }}
              }}
            }}";
        }

        private static bool IsEnvironmentVariableQuery(QueryExpression query, string schemaName)
        {
            return query.EntityName == EnvironmentVariableDefinition.EntityLogicalName
                && query.Criteria.Conditions.Any(c =>
                    c.AttributeName == EnvironmentVariableDefinition.Fields.SchemaName
                    && c.Values.Count == 1
                    && string.Equals(c.Values[0] as string, schemaName, StringComparison.Ordinal));
        }

        private static INSObject BuildInsObject(string identifier, int aggregateVersion, string statusCode)
        {
            return BuildMessage(identifier, aggregateVersion, statusCode).FromJSON<INSObject>();
        }

        private static INSObject BuildInsObjectWithSchemaVersion(string identifier, string schemaVersion)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""metadata"": {{ ""schemaVersion"": ""{schemaVersion}"" }},
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }}
              }}
            }}".FromJSON<INSObject>();
        }

        private static INSObject BuildInsObjectWithIssuerCountry(string identifier, int aggregateVersion, string statusCode, string countryId)
        {
            return BuildMessageWithIssuer(
                identifier,
                aggregateVersion,
                statusCode,
                issuerName: "Test Co",
                line1: "1 St",
                line2: null,
                city: "City",
                postcode: "AA1 1AA",
                personName: null,
                email: null,
                phone: null,
                country: countryId).FromJSON<INSObject>();
        }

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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
                ? $@"""subordinateTradeCountrySubDivision"": {{ ""identifier"": ""{regionIdentifier}"" }},"
                : string.Empty;

            return $@"{{
              ""aggregateVersion"": {aggregateVersion},
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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

        private static PostalAddress BuildPostalAddress(string lineOne, string lineTwo, string city, string postcode, string countryId)
        {
            var json = $@"{{
              ""lineOne"": {ToJsonValue(lineOne)},
              ""lineTwo"": {ToJsonValue(lineTwo)},
              ""cityName"": {ToJsonValue(city)},
              ""postcodeCode"": {ToJsonValue(postcode)},
              ""countryId"": {ToJsonValue(countryId)}
            }}";
            return json.FromJSON<PostalAddress>();
        }

        private static string ToJsonValue(string value)
        {
            return value == null ? "null" : $"\"{value}\"";
        }

        /// <summary>
        /// Extracts the commodity complement entities attached to the given entity's RelatedEntities
        /// collection under the ImporterNotification-to-CommodityComplement relationship, or an empty
        /// list if no such relationship entry exists.
        /// </summary>
        private static List<defraimp_commoditycomplement> GetAttachedCommodityComplements(Entity entity)
        {
            var relationship = new Relationship(defraimp_commoditycomplement.Fields.defraimp_importernotification_defraimp_commoditycomplement_ImporterNotification);

            if (!entity.RelatedEntities.TryGetValue(relationship, out var collection))
            {
                return new List<defraimp_commoditycomplement>();
            }

            return collection.Entities
                .Select(e => e.ToEntity<defraimp_commoditycomplement>())
                .ToList();
        }

        private static string BuildUpdateMessageWithConsignmentItems(string identifier, string consignmentItemsJson)
        {
            return $@"{{
              ""aggregateVersion"": 2,
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
              ""data"": {{
                ""exchangedDocument"": {{
                  ""identifier"": ""{identifier}"",
                  ""notificationStatusCode"": ""SUBMITTED"",
                  ""versionId"": 1
                }},
                ""specifiedConsignment"": {{
                  ""includedConsignmentItem"": [ {consignmentItemsJson} ]
                }}
              }}
            }}";
        }

        private static List<defraimp_animal> GetAnimals(Entity complement)
        {
            var relationship = new Relationship(defraimp_animal.Fields.defraimp_animal_species_defraimp_commoditycomplement);
            if (!complement.RelatedEntities.TryGetValue(relationship, out var collection))
            {
                return new List<defraimp_animal>();
            }

            return collection.Entities.Select(e => e.ToEntity<defraimp_animal>()).ToList();
        }

        private static List<defraimp_identifier> GetIdentifiers(Entity animal)
        {
            var relationship = new Relationship(defraimp_animal.Fields.defraimp_identifier_animal_defraimp_animal);
            if (!animal.RelatedEntities.TryGetValue(relationship, out var collection))
            {
                return new List<defraimp_identifier>();
            }

            return collection.Entities.Select(e => e.ToEntity<defraimp_identifier>()).ToList();
        }

        private List<defraimp_commoditycomplement> SetupExistingNotificationForUpdate(Guid existingId, string identifier)
        {
            var existingRecord = new defraimp_ImporterNotification
            {
                Id = existingId,
                defraimp_ImporterNotificationId = existingId,
                defraimp_Name = identifier,
                defraimp_AggregateVersion = 1,
            };

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { existingRecord }));

            var executedRequests = new List<defraimp_commoditycomplement>();
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e =>
                {
                    if (e is defraimp_commoditycomplement complement)
                    {
                        executedRequests.Add(complement);
                    }
                })
                .Returns(Guid.NewGuid());

            return executedRequests;
        }

        private string BuildMessageWithMinimalTradeLineItem(string identifier, string scientificName, string commonName)
        {
            return $@"{{
              ""aggregateVersion"": 1,
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
              ""metadata"": {{ ""schemaVersion"": ""1.0"" }},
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
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            defraimp_ImporterNotification created = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => created = (defraimp_ImporterNotification)e)
                .Returns(Guid.NewGuid());

            this.sut.UpsertImporterNotification(message);

            Assert.NotNull(created);
            return created;
        }

        private void SetupNoExistingNotification()
        {
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Returns(Guid.NewGuid());
        }

        private Entity CaptureCreate(string message, out Entity created)
        {
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == defraimp_ImporterNotification.EntityLogicalName)))
                .Returns(new EntityCollection());

            Entity captured = null;
            this.orgSvcMock
                .Setup(o => o.Create(It.IsAny<Entity>()))
                .Callback<Entity>(e => captured = e)
                .Returns(Guid.NewGuid());

            var result = this.sut.UpsertImporterNotification(message);
            Assert.True(result.Item1);
            created = captured;
            return captured;
        }

        private void SetupEnvironmentVariable(string schemaName, string defaultValue, string overrideValue)
        {
            var definition = new EnvironmentVariableDefinition
            {
                Id = Guid.NewGuid(),
                DefaultValue = defaultValue,
            };

            if (overrideValue != null)
            {
                definition["envvarvalue." + EnvironmentVariableValue.Fields.Value] =
                    new AliasedValue(EnvironmentVariableValue.EntityLogicalName, EnvironmentVariableValue.Fields.Value, overrideValue);
            }

            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => IsEnvironmentVariableQuery(qe, schemaName))))
                .Returns(new EntityCollection(new List<Entity> { definition }));
        }

        private void SetupTeam(Guid teamId)
        {
            this.orgSvcMock
                .Setup(o => o.RetrieveMultiple(It.Is<QueryExpression>(qe => qe.EntityName == Team.EntityLogicalName)))
                .Returns(new EntityCollection(new List<Entity> { new Team { Id = teamId } }));
        }
    }
}
