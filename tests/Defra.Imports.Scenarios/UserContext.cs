namespace Defra.Imports.Scenarios
{
    using System;

    /// <summary>
    /// The user a scenario is running as.
    /// </summary>
    public class UserContext
    {
        /// <summary>
        /// Gets or sets the active user's system user ID.
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Gets or sets the active user's personas.
        /// </summary>
        public Persona[] Personas { get; set; } = Array.Empty<Persona>();
    }
}
