namespace Defra.Imports.Application.Replacements
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Links an ITAHC or a DOCOM to the record that it replaces or is replaced by, from the reference number that it
    /// holds. Unlike most application services it writes: each link is two explicit updates, one to each record.
    /// </summary>
    public interface IReplacementLinker
    {
        /// <summary>
        /// Links a record to the record that it replaces, found by name from the record's replaced reference number.
        /// When one is found, sets the replaced-by lookup of the record and the replaces lookup of the one found, each
        /// with an explicit update, the record first.
        /// </summary>
        /// <param name="record">The record that holds the replaced reference number.</param>
        /// <param name="replacedReferenceNumber">The replaced reference number.</param>
        /// <returns>The lookup that was set on the record, or null if no record has that name and nothing was written.</returns>
        EntityReference LinkReplaced(EntityReference record, string replacedReferenceNumber);

        /// <summary>
        /// Links a record to the record that replaces it, found by name from the record's replacing reference number.
        /// When one is found, sets the replaces lookup of the record and the replaced-by lookup of the one found, each
        /// with an explicit update, the record first.
        /// </summary>
        /// <param name="record">The record that holds the replacing reference number.</param>
        /// <param name="replacingReferenceNumber">The replacing reference number.</param>
        /// <returns>The lookup that was set on the record, or null if no record has that name and nothing was written.</returns>
        EntityReference LinkReplacing(EntityReference record, string replacingReferenceNumber);
    }
}
