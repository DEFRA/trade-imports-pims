namespace Defra.Imports.Workflows
{
    using System;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Checks the reference arguments that the four field mapping activities share. The legacy
    /// <c>GetRequired</c> argument extension is retired with <c>Defra.Imports.BusinessLogic</c>, so each handler checks
    /// its own required arguments.
    /// </summary>
    internal static class FieldMappingArguments
    {
        /// <summary>Returns a reference argument's value, or fails as the legacy argument extension did.</summary>
        /// <param name="value">The value of the argument.</param>
        /// <param name="argumentName">The name that the failure gives.</param>
        /// <returns>The value.</returns>
        internal static EntityReference Require(EntityReference value, string argumentName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(argumentName);
            }

            return value;
        }
    }
}
