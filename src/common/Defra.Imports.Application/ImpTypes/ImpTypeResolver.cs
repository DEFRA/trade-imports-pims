namespace Defra.Imports.Application.ImpTypes
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class ImpTypeResolver : IImpTypeResolver
    {
        private readonly ImpTypeQueries queries;

        /// <summary>Initializes a new instance of the <see cref="ImpTypeResolver"/> class.</summary>
        /// <param name="queries">The Dataverse queries used to find the imp type.</param>
        public ImpTypeResolver(ImpTypeQueries queries)
        {
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
        }

        /// <inheritdoc/>
        public EntityReference Resolve(string code)
        {
            // Only null means no code, as in the legacy plug-in, so an empty code is still looked up.
            if (code == null)
            {
                return null;
            }

            var impTypeId = this.queries.FindImpTypeId(code);
            return impTypeId.HasValue
                ? new EntityReference(defraimp_imptype.EntityLogicalName, impTypeId.Value)
                : null;
        }
    }
}
