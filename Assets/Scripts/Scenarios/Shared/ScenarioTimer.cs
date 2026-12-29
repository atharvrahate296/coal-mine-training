using UnityEngine;

namespace CoalMineVR.Scenarios
{
    /// <summary>
    /// Timer driven by a caller-supplied time value (never Time.time) so it can be unit tested
    /// without the Unity player loop.
    /// </summary>
    public class ScenarioTimer
    {
        private float startTime;
        private float pausedAtTime;
        private float totalPausedSeconds;
        private bool isPaused;
        private bool isRunning;

        public float LimitSeconds { get; private set; }

        public void Start(float currentTime, float limitSeconds)
        {
            startTime = currentTime;
            LimitSeconds = limitSeconds;
            totalPausedSeconds = 0f;
            isPaused = false;
            isRunning = true;
        }

        public void Pause(float currentTime)
        {
            if (!isRunning || isPaused) return;
            isPaused = true;
            pausedAtTime = currentTime;
        }

        public void Resume(float currentTime)
        {
            if (!isRunning || !isPaused) return;
            totalPausedSeconds += currentTime - pausedAtTime;
            isPaused = false;
        }

        public float Elapsed(float currentTime)
        {
            if (!isRunning) return 0f;
            float endTime = isPaused ? pausedAtTime : currentTime;
            return Mathf.Max(0f, endTime - startTime - totalPausedSeconds);
        }

        public bool IsExpired(float currentTime)
        {
            if (!isRunning || LimitSeconds <= 0f) return false;
            return Elapsed(currentTime) >= LimitSeconds;
        }

        public void Stop()
        {
            isRunning = false;
            isPaused = false;
        }
    }
}
