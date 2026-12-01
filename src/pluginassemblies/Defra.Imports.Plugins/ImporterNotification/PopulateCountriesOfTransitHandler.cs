namespace Defra.Imports.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the post-operation Create (asynchronous) and Update (synchronous) steps of defraimp_importernotification
    /// to the <see cref="ICountriesOfTransitReplacer"/>. A step that does not match the registration contract fails.
    /// Any other failure is not caught, as the legacy plug-in did not catch it.
    /// </summary>
    public sealed class PopulateCountriesOfTransitHandler : IPluginHandler
    {
        private readonly ICountriesOfTransitReplacer replacer;
        private readonly IPluginExecution execution;

        /// <summary>Initializes a new instance of the <see cref="PopulateCountriesOfTransitHandler"/> class.</summary>
        /// <param name="replacer">The service that replaces the countries of transit.</param>
        /// <param name="execution">The current invocation's services.</param>
        public PopulateCountriesOfTransitHandler(ICountriesOfTransitReplacer replacer, IPluginExecution execution)
        {
            this.replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;

            // A mismatch with the registered step is a configuration error, so it fails loudly.
            if (context.PrimaryEntityName != defraimp_ImporterNotification.EntityLogicalName
                || context.Stage != PluginStages.PostOperation
                || !IsRegisteredMessageAndMode(context.MessageName, context.Mode)
                || !context.InputParameters.TryGetValue(PluginInputParameters.Target, out var value)
                || !(value is Entity target))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a post-operation importer notification Create (asynchronous) or Update (synchronous) with a Target.");
            }

            // The countries are replaced with explicit requests, not through the Target, so the Target is not changed.
            this.replacer.Replace(target.Id, target.GetAttributeValue<string>(defraimp_ImporterNotification.Fields.defraimp_routetransitingstates));
        }

        private static bool IsRegisteredMessageAndMode(string messageName, int mode)
        {
            return (string.Equals(messageName, PluginMessages.Create, StringComparison.OrdinalIgnoreCase) && mode == PluginModes.Asynchronous)
                || (string.Equals(messageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase) && mode == PluginModes.Synchronous);
        }
    }
}
