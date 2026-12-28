using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace CoalMineVR.Scenarios
{
    [Serializable]
    public class ScenarioHistoryFile
    {
        public List<ScenarioReport> reports = new List<ScenarioReport>();
    }

    /// <summary>
    /// Stores scenario reports locally: a rolling scenario_log.jsonl (append-only) and an
    /// atomically-written scenario_history.json capped at MaxHistoryEntries. Takes a base
    /// directory parameter so tests can point it at a temp folder instead of persistentDataPath.
    /// </summary>
    public static class ScenarioStorage
    {
        public const string HistoryFileName = "scenario_history.json";
        public const string LogFileName = "scenario_log.jsonl";
        public const int MaxHistoryEntries = 200;

        public static void SaveReport(string baseDirectory, ScenarioReport report)
        {
            if (report == null || string.IsNullOrEmpty(baseDirectory)) return;
            AppendLog(baseDirectory, report);
            AppendHistory(baseDirectory, report);
        }

        private static void AppendLog(string baseDirectory, ScenarioReport report)
        {
            try
            {
                if (!Directory.Exists(baseDirectory)) Directory.CreateDirectory(baseDirectory);
                string logPath = Path.Combine(baseDirectory, LogFileName);
                File.AppendAllText(logPath, JsonUtility.ToJson(report) + "\n", Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioStorage] Failed writing scenario_log.jsonl: " + ex.Message);
            }
        }

        private static void AppendHistory(string baseDirectory, ScenarioReport report)
        {
            try
            {
                if (!Directory.Exists(baseDirectory)) Directory.CreateDirectory(baseDirectory);
                string historyPath = Path.Combine(baseDirectory, HistoryFileName);
                ScenarioHistoryFile history = LoadHistoryOrRecover(historyPath);
                history.reports.Add(report);

                if (history.reports.Count > MaxHistoryEntries)
                    history.reports.RemoveRange(0, history.reports.Count - MaxHistoryEntries);

                string tempPath = historyPath + ".tmp";
                File.WriteAllText(tempPath, JsonUtility.ToJson(history, true), Encoding.UTF8);

                if (File.Exists(historyPath)) File.Delete(historyPath);
                File.Move(tempPath, historyPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioStorage] Failed writing scenario_history.json: " + ex.Message);
            }
        }

        public static ScenarioHistoryFile LoadHistory(string baseDirectory)
        {
            string historyPath = Path.Combine(baseDirectory ?? string.Empty, HistoryFileName);
            return LoadHistoryOrRecover(historyPath);
        }

        private static ScenarioHistoryFile LoadHistoryOrRecover(string historyPath)
        {
            if (!File.Exists(historyPath)) return new ScenarioHistoryFile();

            try
            {
                string raw = File.ReadAllText(historyPath, Encoding.UTF8);
                if (!string.IsNullOrEmpty(raw))
                {
                    ScenarioHistoryFile parsed = JsonUtility.FromJson<ScenarioHistoryFile>(raw);
                    if (parsed != null && parsed.reports != null) return parsed;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioStorage] History JSON corrupt, recovering: " + ex.Message);
            }

            try
            {
                string corrupt = historyPath + ".corrupt";
                if (File.Exists(corrupt)) File.Delete(corrupt);
                File.Move(historyPath, corrupt);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioStorage] Could not rename corrupt history JSON: " + ex.Message);
            }

            return new ScenarioHistoryFile();
        }
    }
}
