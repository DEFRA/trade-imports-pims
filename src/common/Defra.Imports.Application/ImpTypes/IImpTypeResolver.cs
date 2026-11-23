namespace Defra.Imports.Application.ImpTypes
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Resolves the imp type that an importer notification names by code. It only reads; it never writes.
    /// </summary>
    public interface IImpTypeResolver
    {
        /// <summary>Finds the imp type that has the given code.</summary>
        /// <param name="code">The imp type code held by the importer notification. A null code is not looked up.</param>
        /// <returns>A reference to the matching imp type, or null if the code is null or no imp type has it.</returns>
        EntityReference Resolve(string code);
    }
}
