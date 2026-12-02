namespace Defra.Imports.Plugins.Itahc
{
    using System;
    using Defra.Imports.Application.Replacements;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the post-operation, synchronous Create and Update steps of defraimp_itahc and defraimp_docom to the
    /// <see cref="IReplacementLinker"/>. A step that does not match the registration contract fails. Any other failure
    /// is not caught, as the legacy plug-in did not catch it.
    /// </summary>
    public sealed class PopulateReplacesAndReplacedByHandler : IPluginHandler
    {
        private readonly IReplacementLinker linker;
        private readonly IPluginExecution execution;

        /// <summary>Initializes a new instance of the <see cref="PopulateReplacesAndReplacedByHandler"/> class.</summary>
        /// <param name="linker">The replacement linker.</param>
        /// <param name="execution">The current invocation's services.</param>
        public PopulateReplacesAndReplacedByHandler(IReplacementLinker linker, IPluginExecution execution)
        {
            this.linker = linker ?? throw new ArgumentNullException(nameof(linker));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;

            // A mismatch with the registered step is a configuration error, so it fails loudly.
            if (!IsSupportedEntity(context.PrimaryEntityName)
                || context.Stage != PluginStages.PostOperation
                || context.Mode != PluginModes.Synchronous
                || !IsCreateOrUpdate(context.MessageName)
                || !context.InputParameters.TryGetValue(PluginInputParameters.Target, out var value)
                || !(value is Entity target)
                || !IsSupportedEntity(target.LogicalName))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous post-operation ITAHC or DOCOM Create or Update with a Target.");
            }

            // The linker writes both records with explicit updates, because this is a post-operation step. The lookup is
            // also set on the Target, as the legacy plug-in did, so that the Target reflects what was written. Only the
            // presence of a reference number is checked, so a null one is still looked up.
            var record = target.ToEntityReference();
            if (target.Contains(defraimp_itahc.Fields.defraimp_ReplacedReferenceNumber))
            {
                var replacedBy = this.linker.LinkReplaced(record, target.GetAttributeValue<string>(defraimp_itahc.Fields.defraimp_ReplacedReferenceNumber));
                if (replacedBy != null)
                {
                    target[defraimp_itahc.Fields.defraimp_ReplacedById] = replacedBy;
                }
            }

            if (target.Contains(defraimp_itahc.Fields.defraimp_ReplacingReferenceNumber))
            {
                var replaces = this.linker.LinkReplacing(record, target.GetAttributeValue<string>(defraimp_itahc.Fields.defraimp_ReplacingReferenceNumber));
                if (replaces != null)
                {
                    target[defraimp_itahc.Fields.defraimp_ReplacesId] = replaces;
                }
            }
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
