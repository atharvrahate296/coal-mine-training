using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoalMineVR.Scenarios
{
    public static class ScenarioDefinitionLoader
    {
        public class LoadResult
        {
            public ScenarioDefinition definition;
            public List<string> errors = new List<string>();
            public bool Success => definition != null && errors.Count == 0;
        }

        /// <summary>Loads and validates Resources/Scenarios/&lt;scenarioId&gt;.json. Never throws.</summary>
        public static LoadResult Load(string scenarioId)
        {
            LoadResult result = new LoadResult();

            if (string.IsNullOrEmpty(scenarioId))
            {
                result.errors.Add("Scenario id is empty.");
                return result;
            }

            TextAsset asset = null;
            try
            {
                asset = Resources.Load<TextAsset>("Scenarios/" + scenarioId);
            }
            catch (Exception ex)
            {
                result.errors.Add("Resource load failed: " + ex.Message);
                return result;
            }

            if (asset == null)
            {
                result.errors.Add("Scenario resource not found: Scenarios/" + scenarioId);
                return result;
            }

            ScenarioDefinition definition = null;
            try
            {
                definition = JsonUtility.FromJson<ScenarioDefinition>(asset.text);
            }
            catch (Exception ex)
            {
                result.errors.Add("JSON parse failed: " + ex.Message);
                return result;
            }

            if (definition == null)
            {
                result.errors.Add("Scenario JSON parsed to null.");
                return result;
            }

            List<string> validationErrors = Validate(definition);
            if (validationErrors.Count > 0)
            {
                result.errors.AddRange(validationErrors);
                return result;
            }

            result.definition = definition;
            return result;
        }

        /// <summary>Structural validation only; does not touch Resources, so it is unit-testable directly.</summary>
        public static List<string> Validate(ScenarioDefinition definition)
        {
            List<string> errors = new List<string>();

            if (definition == null)
            {
                errors.Add("Definition is null.");
                return errors;
            }

            HashSet<string> seenCheckIds = new HashSet<string>();
            if (definition.checks != null)
            {
                foreach (ScenarioCheck check in definition.checks)
                {
                    if (check == null)
                    {
                        errors.Add("Null check entry.");
                        continue;
                    }

                    if (string.IsNullOrEmpty(check.id))
                    {
                        errors.Add("Check is missing an id.");
                        continue;
                    }

                    if (!seenCheckIds.Add(check.id))
                        errors.Add("Duplicate check id: " + check.id);

                    if (check.options == null || check.options.Count < 2)
                        errors.Add("Check " + check.id + " needs at least 2 options.");

                    bool correctFound = false;
                    if (check.options != null)
                    {
                        foreach (ScenarioCheckOption option in check.options)
                        {
                            if (option != null && option.id == check.correctOptionId)
                                correctFound = true;
                        }
                    }

                    if (!correctFound)
                        errors.Add("Check " + check.id + " has an unknown correctOptionId: " + check.correctOptionId);
                }
            }

            return errors;
        }
    }
}
