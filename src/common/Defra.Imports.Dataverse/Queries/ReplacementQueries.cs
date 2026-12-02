namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk.Client;

    /// <summary>
    /// Read-only queries that find the ITAHC or DOCOM that another one replaces or is replaced by.
    /// </summary>
    public class ReplacementQueries
    {
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="ReplacementQueries"/> class.</summary>
        /// <param name="context">The invocation-local context, which these read-only queries stop tracking.</param>
        public ReplacementQueries(ImportsContext context)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));

            // These queries are read-only, so avoid change tracking on the invocation-local context.
            this.context.MergeOption = MergeOption.NoTracking;
        }

        /// <summary>
        /// Finds the record of the given table whose name is the given reference number. The lookup is not ordered or
        /// limited to a single record, so the first match returned is used.
        /// </summary>
        /// <param name="logicalName">The table to read: an ITAHC or a DOCOM.</param>
        /// <param name="referenceNumber">The reference number, which is the name of the record sought.</param>
        /// <returns>The identifier of the matching record, or null if there is none.</returns>
        public Guid? FindIdByName(string logicalName, string referenceNumber)
        {
            // TODO: the legacy plug-in read every match and used the first, so this does not add Take(1) and
            // preserves that behaviour. The result for a duplicated name is arbitrary and should be investigated, as
            // should the absence of a filter on the state of the record, which lets an inactive one match.
            switch (logicalName)
            {
                case defraimp_itahc.EntityLogicalName:
                    var itahcs =
                        from itahc in this.context.defraimp_itahcSet
                        where itahc.defraimp_name == referenceNumber
                        select new { itahc.defraimp_itahcId };
                    return itahcs.FirstOrDefault()?.defraimp_itahcId;
                case defraimp_docom.EntityLogicalName:
                    var docoms =
                        from docom in this.context.defraimp_docomSet
                        where docom.defraimp_name == referenceNumber
                        select new { docom.defraimp_docomId };
                    return docoms.FirstOrDefault()?.defraimp_docomId;
                default:
                    throw new ArgumentException($"Replacements are not supported for '{logicalName}'.", nameof(logicalName));
            }
        }
    }
}
