namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk.Client;

    /// <summary>
    /// Read-only queries over imp types.
    /// </summary>
    public class ImpTypeQueries
    {
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="ImpTypeQueries"/> class.</summary>
        /// <param name="context">The invocation-local context, which these read-only queries stop tracking.</param>
        public ImpTypeQueries(ImportsContext context)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));

            // These queries are read-only, so avoid change tracking on the invocation-local context.
            this.context.MergeOption = MergeOption.NoTracking;
        }

        /// <summary>
        /// Finds the imp type that has the given code. The lookup is not ordered or limited to a single record, so the
        /// first match returned is used.
        /// </summary>
        /// <param name="code">The imp type code.</param>
        /// <returns>The identifier of the matching imp type, or null if there is none.</returns>
        public Guid? FindImpTypeId(string code)
        {
            var query =
                from impType in this.context.defraimp_imptypeSet
                where impType.defraimp_code == code
                select new { impType.defraimp_imptypeId };

            // TODO: the legacy plug-in read every match and used the first, so this does not add Take(1) and
            // preserves that behaviour. The result for a duplicated code is arbitrary and should be investigated,
            // as should the absence of a filter on the state of the imp type, which lets an inactive one match.
            return query.FirstOrDefault()?.defraimp_imptypeId;
        }
    }
}
