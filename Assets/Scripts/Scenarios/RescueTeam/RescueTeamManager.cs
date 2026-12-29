namespace CoalMineVR.Scenarios.RescueTeam
{
    /// <summary>
    /// Underground Mine Rescue Team Operation scenario. The whole flow is in ScenarioManagerBase and
    /// the content is in Resources/Scenarios/rescue_team.json.
    /// </summary>
    public class RescueTeamManager : ScenarioManagerBase
    {
        public const string ScenarioId = "rescue_team";
        public const string SessionCode = "S05_RESCUE";

        public override string DefinitionId => ScenarioId;
        public override string BackendCode => SessionCode;
        protected override string SpokenName => "rescue team scenario";
    }
}
