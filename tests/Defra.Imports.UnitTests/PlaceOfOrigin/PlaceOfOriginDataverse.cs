namespace Defra.Imports.UnitTests.PlaceOfOrigin
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;

    // A strict organisation service over an in-memory store, for the place of origin counters. The legacy repository
    // reads with RetrieveMultiple(QueryExpression) and the migrated code reads with Execute(RetrieveMultipleRequest), so
    // this answers both from the same store, and writes change the store so that later reads see them. Every call is
    // recorded, in order, in Events. It is specific to these counters, so it is kept beside their tests and not in Support.
    internal sealed class PlaceOfOriginDataverse
    {
        private readonly Dictionary<string, List<Entity>> store = new Dictionary<string, List<Entity>>();
        private readonly Dictionary<string, Exception> failures = new Dictionary<string, Exception>();

        public PlaceOfOriginDataverse()
        {
            this.Service.Setup(service => service.Execute(It.IsAny<OrganizationRequest>())).Returns<OrganizationRequest>(this.Execute);
            this.Service.Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>())).Returns<QueryBase>(this.RetrieveMultiple);
            this.Service
                .Setup(service => service.Retrieve(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<ColumnSet>()))
                .Returns<string, Guid, ColumnSet>(this.Retrieve);
            this.Service.Setup(service => service.Update(It.IsAny<Entity>())).Callback<Entity>(this.Update);
        }

        public Mock<IOrganizationService> Service { get; } = new Mock<IOrganizationService>(MockBehavior.Strict);

        // Every query, retrieve and update in order, as "Query:table", "Retrieve:table" and "Update:table".
        public List<string> Events { get; } = new List<string>();

        // The entities sent to Update, in order.
        public List<Entity> Updates { get; } = new List<Entity>();

        // The query columns of each retrieve, in order.
        public List<ColumnSet> RetrieveColumns { get; } = new List<ColumnSet>();

        public PlaceOfOriginDataverse Seed(params Entity[] entities)
        {
            foreach (var entity in entities)
            {
                this.Table(entity.LogicalName).Add(entity);
            }

            return this;
        }

        // Seeds the TRACES setting that the counter managers read, with the value as stored (it may not be a Boolean).
        public PlaceOfOriginDataverse WithTraces(string value)
        {
            return this.Seed(new defraexp_configurationparameter
            {
                defraexp_configurationparameterId = Guid.NewGuid(),
                defraexp_Key = "defraimp_traces_enabled",
                defraexp_Value = value,
            });
        }

        // Makes a read of the table fail, as a service fault would.
        public PlaceOfOriginDataverse FailReadsOf(string logicalName, Exception failure)
        {
            this.failures["Query:" + logicalName] = failure;
            this.failures["Retrieve:" + logicalName] = failure;
            return this;
        }

        public defraimp_placeoforigin Stored(Guid id)
        {
            return this.Table(defraimp_placeoforigin.EntityLogicalName).OfType<defraimp_placeoforigin>().Single(place => place.Id == id);
        }

        public int Reads(string logicalName)
        {
            return this.Events.Count(name => name == "Query:" + logicalName || name == "Retrieve:" + logicalName);
        }

        private static bool Matches(Entity entity, FilterExpression filter)
        {
            var all = filter.Conditions.Select(condition => Matches(entity, condition))
                .Concat(filter.Filters.Select(child => Matches(entity, child)))
                .ToList();
            return filter.FilterOperator == LogicalOperator.Or ? all.Any(match => match) : all.All(match => match);
        }

        private static bool Matches(Entity entity, ConditionExpression condition)
        {
            if (condition.Operator != ConditionOperator.Equal)
            {
                throw new NotSupportedException("The in-memory store supports only Equal conditions, not " + condition.Operator + ".");
            }

            var expected = condition.Values.Single();
            if (condition.AttributeName == entity.LogicalName + "id")
            {
                return entity.Id.Equals(expected);
            }

            return entity.Attributes.TryGetValue(condition.AttributeName, out var actual) && actual != null && actual.Equals(expected);
        }

        private List<Entity> Table(string logicalName)
        {
            if (!this.store.TryGetValue(logicalName, out var table))
            {
                table = new List<Entity>();
                this.store[logicalName] = table;
            }

            return table;
        }

        private void Record(string name)
        {
            this.Events.Add(name);
            if (this.failures.TryGetValue(name, out var failure))
            {
                throw failure;
            }
        }

        private EntityCollection Query(QueryBase queryBase)
        {
            var query = (QueryExpression)queryBase;
            this.Record("Query:" + query.EntityName);
            var matches = this.Table(query.EntityName).Where(entity => Matches(entity, query.Criteria)).ToList();
            return new EntityCollection(matches) { EntityName = query.EntityName };
        }

        private OrganizationResponse Execute(OrganizationRequest request)
        {
            var collection = this.Query(((RetrieveMultipleRequest)request).Query);
            return new RetrieveMultipleResponse
            {
                Results = new ParameterCollection { { "EntityCollection", collection } },
            };
        }

        private EntityCollection RetrieveMultiple(QueryBase query)
        {
            return this.Query(query);
        }

        private Entity Retrieve(string logicalName, Guid id, ColumnSet columns)
        {
            this.Record("Retrieve:" + logicalName);
            this.RetrieveColumns.Add(columns);
            var stored = this.Table(logicalName).Single(entity => entity.Id == id);
            if (columns.AllColumns)
            {
                return stored;
            }

            var copy = (Entity)Activator.CreateInstance(stored.GetType());
            copy.LogicalName = stored.LogicalName;
            copy.Id = stored.Id;
            foreach (var column in columns.Columns.Where(stored.Attributes.ContainsKey))
            {
                copy[column] = stored[column];
            }

            return copy;
        }

        private void Update(Entity entity)
        {
            this.Record("Update:" + entity.LogicalName);
            this.Updates.Add(entity);
            var stored = this.Table(entity.LogicalName).SingleOrDefault(candidate => candidate.Id == entity.Id);
            if (stored != null)
            {
                foreach (var attribute in entity.Attributes)
                {
                    stored[attribute.Key] = attribute.Value;
                }
            }
        }
    }
}
