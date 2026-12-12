namespace Defra.Imports.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Application.ImpTypes;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the pre-operation, synchronous Create and Update steps of defraimp_importernotification to the
    /// <see cref="IImpTypeResolver"/>. A step that does not match the registration contract fails. Any other failure
    /// is not caught, as the legacy plug-in did not catch it.
    /// </summary>
    public sealed class PopulateImpTypeHandler : IPluginHandler
    {
        private readonly IImpTypeResolver resolver;
        private readonly IPluginExecution execution;

        /// <summary>Initializes a new instance of the <see cref="PopulateImpTypeHandler"/> class.</summary>
        /// <param name="resolver">The imp type resolver.</param>
        /// <param name="execution">The current invocation's services.</param>
        public PopulateImpTypeHandler(IImpTypeResolver resolver, IPluginExecution execution)
        {
            this.resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;

            // A mismatch with the registered step is a configuration error, so it fails loudly.
            if (context.PrimaryEntityName != defraimp_ImporterNotification.EntityLogicalName
                || context.Stage != PluginStages.PreOperation
                || context.Mode != PluginModes.Synchronous
                || !IsCreateOrUpdate(context.MessageName)
                || !context.InputParameters.TryGetValue(PluginInputParameters.Target, out var value)
                || !(value is Entity target))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous pre-operation importer notification Create or Update with a Target.");
            }

            // The Target is a pre-operation Target, so setting the lookup on it is the write: Dataverse saves it with
            // the operation and no Update is issued. Only the lookup is set, and only when an imp type matches.
            // TODO: a missing code or an unmatched code leaves any existing lookup as it is, so clearing or correcting
            // the code on an Update can leave a stale imp type. This is preserved from the legacy plug-in and should
            // be investigated.
            var impType = this.resolver.Resolve(target.GetAttributeValue<string>(defraimp_ImporterNotification.Fields.defraimp_ImpType));
            if (impType != null)
            {
                target[defraimp_ImporterNotification.Fields.defraimp_imptypeid] = impType;
            }
        }

        private static bool IsCreateOrUpdate(string messageName)
        {
            return string.Equals(messageName, PluginMessages.Create, StringComparison.OrdinalIgnoreCase)
                || string.Equals(messageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase);
        }
    }
}
