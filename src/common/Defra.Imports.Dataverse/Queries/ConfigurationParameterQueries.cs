namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk.Client;

    /// <summary>
    /// Read-only queries over configuration parameters, which any capability may use to read a setting by its key.
    /// </summary>
    public class ConfigurationParameterQueries
    {
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="ConfigurationParameterQueries"/> class.</summary>
        /// <param name="context">The invocation-local context, which these read-only queries stop tracking.</param>
        public ConfigurationParameterQueries(ImportsContext context)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));

            // These queries are read-only, so avoid change tracking on the invocation-local context.
            this.context.MergeOption = MergeOption.NoTracking;
        }

        /// <summary>
        /// Gets the value of a configuration parameter. The lookup is not ordered or constrained to a single record,
        /// so the first match returned is used.
        /// </summary>
        /// <param name="key">The key of the configuration parameter.</param>
        /// <returns>The value, or null if there is no such parameter or it has no value.</returns>
        public string GetConfigurationParameterValue(string key)
        {
            var query =
                from parameter in this.context.defraexp_configurationparameterSet
                where parameter.defraexp_Key == key
                select new defraexp_configurationparameter
                {
                    defraexp_Value = parameter.defraexp_Value,
                };

            return query.FirstOrDefault()?.defraexp_Value;
        }
    }
}
