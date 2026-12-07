namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>
    /// Reads the current value of an environment variable. The value of a variable is the override that is in force
    /// in the environment, if there is one, and otherwise the default value of its definition.
    /// </summary>
    public class EnvironmentVariableQueries
    {
        // The alias of the link to the override, which names the attribute that the override is returned in.
        private const string ValueAlias = "envvarvalue";

        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="EnvironmentVariableQueries"/> class.</summary>
        /// <param name="service">The current invocation's organisation service.</param>
        public EnvironmentVariableQueries(IOrganizationService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary>
        /// Gets the current value of the environment variable that has the given schema name. The definition and its
        /// override, if any, are read in one query, by a left outer join. The first definition returned is used.
        /// </summary>
        /// <param name="schemaName">The schema name of the environment variable, matched with equality.</param>
        /// <returns>
        /// The override if it is not blank, otherwise the default value of the definition, which may itself be blank;
        /// or null if there is no such definition.
        /// </returns>
        public string GetValue(string schemaName)
        {
            var query = new QueryExpression(EnvironmentVariableDefinition.EntityLogicalName);
            query.Criteria.AddCondition(new ConditionExpression(EnvironmentVariableDefinition.Fields.SchemaName, ConditionOperator.Equal, schemaName));
            query.ColumnSet = new ColumnSet(EnvironmentVariableDefinition.Fields.DefaultValue);

            var valueLink = query.AddLink(
                EnvironmentVariableValue.EntityLogicalName,
                EnvironmentVariableDefinition.Fields.EnvironmentVariableDefinitionId,
                EnvironmentVariableValue.Fields.EnvironmentVariableDefinitionId,
                JoinOperator.LeftOuter);
            valueLink.EntityAlias = ValueAlias;
            valueLink.Columns = new ColumnSet(EnvironmentVariableValue.Fields.Value);

            var definition = this.service.RetrieveMultiple(query).Entities.FirstOrDefault();
            if (definition == null)
            {
                return null;
            }

            var currentValue = definition.GetAttributeValue<AliasedValue>(ValueAlias + "." + EnvironmentVariableValue.Fields.Value)?.Value as string;

            return string.IsNullOrWhiteSpace(currentValue)
                ? definition.GetAttributeValue<string>(EnvironmentVariableDefinition.Fields.DefaultValue)
                : currentValue;
        }
    }
}
