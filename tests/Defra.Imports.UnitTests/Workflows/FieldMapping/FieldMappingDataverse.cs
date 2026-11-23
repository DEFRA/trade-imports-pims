namespace Defra.Imports.UnitTests.Workflows.FieldMapping
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.ServiceModel;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;

    // A small in-memory stand-in for the records that the field mapping activities read and update. A retrieve returns
    // only the requested columns that hold a value, as Dataverse does, and every request is recorded in order, so that
    // a test can assert on what was read, in which order, and what was written. The same set-up serves the legacy and
    // the migrated activities, because both retrieve and update through IOrganizationService.
    internal sealed class FieldMappingDataverse
    {
        private readonly Dictionary<string, Entity> records = new Dictionary<string, Entity>();
        private readonly Dictionary<string, Exception> retrieveFailures = new Dictionary<string, Exception>();

        public FieldMappingDataverse(Mock<IOrganizationService> service)
        {
            service
                .Setup(value => value.Retrieve(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<ColumnSet>()))
                .Returns<string, Guid, ColumnSet>(this.Retrieve);
            service
                .Setup(value => value.Update(It.IsAny<Entity>()))
                .Callback<Entity>(this.RecordUpdate);
        }

        // Every request in the order it was made, such as "Retrieve webresource" and "Update defraimp_importapplication".
        public IList<string> Calls { get; } = new List<string>();

        public IList<RetrievalCall> Retrievals { get; } = new List<RetrievalCall>();

        public IList<Entity> Updates { get; } = new List<Entity>();

        public Exception UpdateFailure { get; set; }

        public static string KeyOf(string logicalName, Guid id)
        {
            return logicalName + "/" + id;
        }

        public FieldMappingDataverse AddRecord(EntityReference reference, IDictionary<string, object> attributes)
        {
            var entity = new Entity(reference.LogicalName, reference.Id);
            foreach (var attribute in attributes)
            {
                entity[attribute.Key] = attribute.Value;
            }

            this.records[KeyOf(reference.LogicalName, reference.Id)] = entity;
            return this;
        }

        public FieldMappingDataverse AddResource(EntityReference reference, string xml, bool withByteOrderMark = false)
        {
            return this.AddRecord(reference, new Dictionary<string, object> { { "content", FieldMappingTestData.Base64(xml, withByteOrderMark) } });
        }

        public FieldMappingDataverse AddResourceWithRawContent(EntityReference reference, string content)
        {
            return this.AddRecord(reference, new Dictionary<string, object> { { "content", content } });
        }

        public FieldMappingDataverse AddResourceWithoutContent(EntityReference reference)
        {
            return this.AddRecord(reference, new Dictionary<string, object>());
        }

        public FieldMappingDataverse AddMatchRecord(EntityReference reference, IDictionary<string, bool> flags)
        {
            return this.AddRecord(reference, flags.ToDictionary(flag => flag.Key, flag => (object)flag.Value));
        }

        public FieldMappingDataverse FailRetrieveOf(string logicalName, Exception failure)
        {
            this.retrieveFailures[logicalName] = failure;
            return this;
        }

        public int CountOf(string call)
        {
            return this.Calls.Count(value => value == call);
        }

        private Entity Retrieve(string logicalName, Guid id, ColumnSet columns)
        {
            this.Calls.Add("Retrieve " + logicalName);
            this.Retrievals.Add(new RetrievalCall(logicalName, id, columns.Columns.ToList()));

            if (this.retrieveFailures.TryGetValue(logicalName, out var failure))
            {
                throw failure;
            }

            if (!this.records.TryGetValue(KeyOf(logicalName, id), out var stored))
            {
                throw new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), logicalName + " With Id = " + id + " Does Not Exist");
            }

            var result = new Entity(stored.LogicalName, stored.Id);
            foreach (var attribute in stored.Attributes.Where(value => columns.Columns.Contains(value.Key, StringComparer.OrdinalIgnoreCase)))
            {
                result[attribute.Key] = attribute.Value;
            }

            return result;
        }

        private void RecordUpdate(Entity entity)
        {
            this.Calls.Add("Update " + entity.LogicalName);
            this.Updates.Add(entity);

            if (this.UpdateFailure != null)
            {
                throw this.UpdateFailure;
            }
        }

        internal sealed class RetrievalCall
        {
            public RetrievalCall(string logicalName, Guid id, IList<string> columns)
            {
                this.LogicalName = logicalName;
                this.Id = id;
                this.Columns = columns;
            }

            public string LogicalName { get; }

            public Guid Id { get; }

            public IList<string> Columns { get; }
        }
    }
}
