namespace CoalMineVR.Scenarios.VentilationFailure
{
    /// <summary>
    /// Ventilation Failure scenario. The whole flow is in ScenarioManagerBase and
    /// the content is in Resources/Scenarios/vent_failure.json.
    /// </summary>
    public class VentilationFailureManager : ScenarioManagerBase
    {
        public const string ScenarioId = "vent_failure";
        public const string SessionCode = "S03_VENT_FAILURE";

        public override string DefinitionId => ScenarioId;
        public override string BackendCode => SessionCode;
        protected override string SpokenName => "ventilation scenario";
    }
}
