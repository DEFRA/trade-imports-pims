namespace Defra.Imports.Scenarios
{
    /// <summary>
    /// The environmental context for a scenario.
    /// </summary>
    /// <param name="userContext">The user context.</param>
    public class ScenarioEnvironmentContext(UserContext userContext)
    {
        /// <summary>
        /// Gets the user context for the scenario.
        /// </summary>
        public UserContext UserContext { get; } = userContext;
    }
}
