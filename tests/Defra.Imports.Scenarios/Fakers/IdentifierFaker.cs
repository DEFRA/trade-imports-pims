namespace Defra.Imports.Scenarios.Fakers
{
    using Defra.Imports.Model;

    /// <summary>
    /// A <see cref="RecordFaker{TEntity}"/> for <see cref="defraimp_identifier"/> records - the child records shown in the
    /// Identifier subgrid of an animal.
    /// </summary>
    public class IdentifierFaker : RecordFaker<defraimp_identifier>
    {
        private static readonly string[] Names = { "microchip", "passport", "tattoo", "ear_tag", "leg_ring" };

        /// <summary>
        /// Initializes a new instance of the <see cref="IdentifierFaker"/> class.
        /// </summary>
        public IdentifierFaker()
        {
            // The Animal lookup is set by the parent record when the identifier is deep inserted.
            this.RuleFor(i => i.defraimp_Name, f => f.PickRandom(Names));
            this.RuleFor(i => i.defraimp_value, f => f.Random.ReplaceNumbers("##########"));
        }
    }
}
