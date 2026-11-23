namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk.Client;

    /// <summary>
    /// Read-only queries over import risk levels.
    /// </summary>
    public class ImportRiskLevelQueries
    {
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="ImportRiskLevelQueries"/> class.</summary>
        /// <param name="context">The invocation-local context, which these read-only queries stop tracking.</param>
        public ImportRiskLevelQueries(ImportsContext context)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));

            // These queries are read-only, so avoid change tracking on the invocation-local context.
            this.context.MergeOption = MergeOption.NoTracking;
        }

        /// <summary>
        /// Finds an import risk level by its name. The lookup is not ordered, limited to a single record or filtered on
        /// state, so the first match returned is used.
        /// </summary>
        /// <param name="name">The name of the risk level, matched with equality.</param>
        /// <returns>The identifier of the risk level, or null if there is none.</returns>
        public defraimp_importrisklevel FindByName(string name)
        {
            var query =
                from riskLevel in this.context.defraimp_importrisklevelSet
                where riskLevel.defraimp_name == name
                select new defraimp_importrisklevel
                {
                    defraimp_importrisklevelId = riskLevel.defraimp_importrisklevelId,
                };

            // TODO: the legacy repository read every match and used the first, so this does not add Take(1) and
            // preserves that behaviour. The result for a duplicated name is arbitrary and an inactive risk level can
            // match; both should be investigated.
            return query.FirstOrDefault();
        }
    }
}
