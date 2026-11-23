namespace Defra.Imports.Plugins.Itahc
{
    using System;
    using Defra.Imports.Application.DevolvedOffices;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the pre-operation, synchronous Create and Update steps of defraimp_itahc and defraimp_docom to the
    /// <see cref="IDevolvedOfficeResolver"/>. A step that does not match the registration contract fails. Any other
    /// failure is not caught, as the legacy plug-in did not catch it.
    /// </summary>
    public sealed class PopulateDevolvedOfficeHandler : IPluginHandler
    {
        private readonly IDevolvedOfficeResolver resolver;
        private readonly IPluginExecution execution;

        /// <summary>Initializes a new instance of the <see cref="PopulateDevolvedOfficeHandler"/> class.</summary>
        /// <param name="resolver">The shared devolved office resolver.</param>
        /// <param name="execution">The current invocation's services.</param>
        public PopulateDevolvedOfficeHandler(IDevolvedOfficeResolver resolver, IPluginExecution execution)
        {
            this.resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;

            // A mismatch with the registered step is a configuration error, so it fails loudly.
            if (!IsSupportedEntity(context.PrimaryEntityName)
                || context.Stage != PluginStages.PreOperation
                || context.Mode != PluginModes.Synchronous
                || !IsCreateOrUpdate(context.MessageName)
                || !context.InputParameters.TryGetValue(PluginInputParameters.Target, out var value)
                || !(value is Entity target)
                || !IsSupportedEntity(target.LogicalName))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous pre-operation ITAHC or DOCOM Create or Update with a Target.");
            }

            // The Target is a pre-operation Target, so setting the attribute on it is the write: Dataverse saves it with
            // the operation and no Update is issued. A postcode that is absent, null or not a string has no region.
            // The result is always set, even when it is null.
            target.Attributes.TryGetValue(defraimp_itahc.Fields.defraimp_PlaceOfDestinationAddressPostcode, out var postcode);
            target[defraimp_itahc.Fields.defraimp_DevolvedOffice] = this.resolver.Resolve(postcode as string);
        }

        private static bool IsSupportedEntity(string logicalName)
        {
            return logicalName == defraimp_itahc.EntityLogicalName || logicalName == defraimp_docom.EntityLogicalName;
        }

        private static bool IsCreateOrUpdate(string messageName)
        {
            return string.Equals(messageName, PluginMessages.Create, StringComparison.OrdinalIgnoreCase)
                || string.Equals(messageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase);
        }
    }
}
