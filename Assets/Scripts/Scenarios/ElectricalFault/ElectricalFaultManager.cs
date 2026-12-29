namespace CoalMineVR.Scenarios.ElectricalFault
{
    /// <summary>
    /// Electrical Fault and Trapped Cable scenario. The whole flow is in ScenarioManagerBase and
    /// the content is in Resources/Scenarios/electrical_fault.json.
    /// </summary>
    public class ElectricalFaultManager : ScenarioManagerBase
    {
        public const string ScenarioId = "electrical_fault";
        public const string SessionCode = "S04_ELECTRICAL";

        public override string DefinitionId => ScenarioId;
        public override string BackendCode => SessionCode;
        protected override string SpokenName => "electrical fault scenario";
    }
}
