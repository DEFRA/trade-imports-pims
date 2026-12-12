namespace Defra.Imports.Plugins.Itahc
{
    using System;
    using Defra.Imports.Application.CommodityIdTypes;
    using Defra.Imports.Dataverse.Extensions;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the pre-operation, synchronous Create and Update steps of defraimp_itahc to the
    /// <see cref="ICommodityIdTypesFormatter"/>. A step that does not match the registration contract fails. A failure
    /// to format is traced and recorded on the Target, and is not rethrown, as the legacy plug-in did.
    /// </summary>
    public sealed class PopulateIntegrationFormattedValuesHandler : IPluginHandler
    {
        private const string PreImageName = "PreImage";
        private const string FormattingFailedText = "Error extracting and formatting id types. View the tracing service for more details";

        private readonly ICommodityIdTypesFormatter formatter;
        private readonly IPluginExecution execution;
        private readonly ILogWriter logger;

        /// <summary>Initializes a new instance of the <see cref="PopulateIntegrationFormattedValuesHandler"/> class.</summary>
        /// <param name="formatter">The commodity id types formatter.</param>
        /// <param name="execution">The current invocation's services.</param>
        /// <param name="logger">The log writer used to trace formatting failures.</param>
        public PopulateIntegrationFormattedValuesHandler(ICommodityIdTypesFormatter formatter, IPluginExecution execution, ILogWriter logger)
        {
            this.formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;

            // A mismatch with the registered step is a configuration error, so it fails loudly rather than being
            // recorded with the formatting failures below.
            var target = GetTarget(context);
            var isUpdate = IsUpdate(context);
            if (isUpdate && !(context.PreEntityImages.Contains(PreImageName) && context.PreEntityImages[PreImageName] is Entity))
            {
                throw new InvalidOperationException("This plug-in requires an Update to have a PreImage.");
            }

            // The Target is a pre-operation Target, so setting the value on it is the write: Dataverse saves it with the
            // operation and no Update is issued. Only the commodity id types attribute is set.
            // TODO: a failure replaces any existing value with the error text, which on an Update overwrites a good
            // value. This is preserved from the legacy plug-in and should be investigated.
            try
            {
                var targetValues = target.ToEntity<defraimp_itahc>().ToCommodityIdTypesContext();
                var preImageValues = isUpdate
                    ? context.PreEntityImages[PreImageName].ToEntity<defraimp_itahc>().ToCommodityIdTypesContext()
                    : null;

                var commodityIdTypes = this.formatter.Format(targetValues, preImageValues);
                if (commodityIdTypes != null)
                {
                    target[defraimp_itahc.Fields.defraimp_CommodityIdTypes] = commodityIdTypes;
                }
            }
            catch (Exception exception)
            {
                target[defraimp_itahc.Fields.defraimp_CommodityIdTypes] = FormattingFailedText;
                this.logger.Log(Severity.Error, nameof(PopulateIntegrationFormattedValues), $"{exception.Message}{Environment.NewLine}{exception.StackTrace}");
            }
        }

        private static Entity GetTarget(IPluginExecutionContext context)
        {
            if (context.PrimaryEntityName != defraimp_itahc.EntityLogicalName
                || context.Stage != PluginStages.PreOperation
                || context.Mode != PluginModes.Synchronous
                || !context.InputParameters.TryGetValue(PluginInputParameters.Target, out var value)
                || !(value is Entity target)
                || target.LogicalName != defraimp_itahc.EntityLogicalName)
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous pre-operation ITAHC Create or Update with a Target.");
            }

            return target;
        }

        private static bool IsUpdate(IPluginExecutionContext context)
        {
            if (string.Equals(context.MessageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.Equals(context.MessageName, PluginMessages.Create, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("This plug-in supports only the Create and Update messages.");
            }

            return false;
        }
    }
}
