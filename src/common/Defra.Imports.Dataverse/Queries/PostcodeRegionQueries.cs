namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Client;

    /// <summary>
    /// Read-only queries over postcode regions.
    /// </summary>
    public class PostcodeRegionQueries
    {
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="PostcodeRegionQueries"/> class.</summary>
        /// <param name="context">The invocation-local context, which these read-only queries stop tracking.</param>
        public PostcodeRegionQueries(ImportsContext context)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));

            // These queries are read-only, so avoid change tracking on the invocation-local context.
            this.context.MergeOption = MergeOption.NoTracking;
        }

        /// <summary>
        /// Finds the postcode region that has the given postcode prefix. The lookup is not ordered, limited to a single
        /// record or filtered on state, so the first match returned is used.
        /// </summary>
        /// <param name="postcodePrefix">The postcode prefix, matched with equality.</param>
        /// <param name="devolvedOffice">
        /// The devolved office of the matching postcode region. It is null if the region has none, which is not the
        /// same as there being no region.
        /// </param>
        /// <returns>True if a postcode region has the prefix, otherwise false.</returns>
        public bool TryFindDevolvedOffice(string postcodePrefix, out EntityReference devolvedOffice)
        {
            var query =
                from region in this.context.defraimp_postcoderegionSet
                where region.defraimp_postcodeprefix == postcodePrefix
                select new defraimp_postcoderegion
                {
                    defraimp_DevolvedOffice = region.defraimp_DevolvedOffice,
                };

            // TODO: the legacy repository read every match and used the first, so this does not add Take(1) and
            // preserves that behaviour. The result for a duplicated prefix is arbitrary and should be investigated,
            // as should the absence of a filter on the state of the postcode region, which lets an inactive one match.
            var match = query.FirstOrDefault();
            devolvedOffice = match?.defraimp_DevolvedOffice;
            return match != null;
        }
    }
}
