using System;
using System.Collections.Generic;
using Unity.Services.Analytics;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.UnityConsent;

public class AnalyticsEventManager : MonoBehaviour
{
    public enum ParameterType
    {
        String,
        Int,
        Float,
        Bool
    }

    [Serializable]
    public class CustomEventParameter
    {
        public string key;
        public ParameterType type = ParameterType.String;
        public string stringValue;
        public int intValue;
        public float floatValue;
        public bool boolValue;
    }

    [Serializable]
    public class CustomEventConfig
    {
        public string eventName;
        public string buttonLabel;
        public List<CustomEventParameter> parameters = new List<CustomEventParameter>();
    }

    public static AnalyticsEventManager Instance { get; private set; }

    [Header("Analytics Settings")]
    [SerializeField] private bool autoFlushOnRecord = true;

    [Header("Custom Events (Match Dashboard Event Manager)")]
    [SerializeField] private List<CustomEventConfig> customEvents = new List<CustomEventConfig>
    {
        new CustomEventConfig { eventName = "LevelStarted", buttonLabel = "Trigger LevelStarted" },
        new CustomEventConfig { eventName = "ItemCollected", buttonLabel = "Trigger ItemCollected" },
        new CustomEventConfig { eventName = "LevelCompleted", buttonLabel = "Trigger LevelCompleted" },
        new CustomEventConfig { eventName = "LevelWin", buttonLabel = "Trigger LevelWin" },
        new CustomEventConfig { eventName = "LevelDied", buttonLabel = "Trigger LevelDied" }
    };

    public IReadOnlyList<CustomEventConfig> CustomEvents => customEvents;
    public string LastStatusMessage { get; private set; } = "Ready";

    public event Action<string> StatusUpdated;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public bool IsAnalyticsReady(out string reason)
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            reason = $"UnityServices is not initialized yet (state: {UnityServices.State}).";
            return false;
        }

        ConsentStatus consent = EndUserConsent.GetConsentState().AnalyticsIntent;
        if (consent != ConsentStatus.Granted)
        {
            reason = $"Analytics consent is {consent}. Grant consent first before sending events.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public void RecordConfiguredEvent(int index)
    {
        if (index < 0 || index >= customEvents.Count)
        {
            SetStatus($"Invalid custom event index: {index}", isWarning: true);
            return;
        }

        RecordConfiguredEvent(customEvents[index]);
    }

    public void RecordConfiguredEvent(CustomEventConfig config)
    {
        if (config == null || string.IsNullOrWhiteSpace(config.eventName))
        {
            SetStatus("Custom event name cannot be empty.", isWarning: true);
            return;
        }

        if (!IsAnalyticsReady(out string reason))
        {
            SetStatus(reason, isWarning: true);
            return;
        }

        if (config.parameters == null || config.parameters.Count == 0)
        {
            AnalyticsService.Instance.RecordEvent(config.eventName);
            SetStatus($"Recorded custom event '{config.eventName}' (no parameters).");
        }
        else
        {
            CustomEvent customEvent = new CustomEvent(config.eventName);
            List<string> paramSummaries = new List<string>(config.parameters.Count);

            foreach (CustomEventParameter param in config.parameters)
            {
                if (string.IsNullOrWhiteSpace(param.key))
                {
                    continue;
                }

                AddParameter(customEvent, param, paramSummaries);
            }

            AnalyticsService.Instance.RecordEvent(customEvent);
            string summary = paramSummaries.Count > 0 ? string.Join(", ", paramSummaries) : "none";
            SetStatus($"Recorded custom event '{config.eventName}' ({summary}).");
        }

        if (autoFlushOnRecord)
        {
            FlushEvents();
        }
    }

    public void RecordCustomEvent(string eventName)
    {
        if (string.IsNullOrWhiteSpace(eventName))
        {
            SetStatus("Custom event name cannot be empty.", isWarning: true);
            return;
        }

        CustomEventConfig matching = customEvents.Find(e =>
            string.Equals(e.eventName, eventName, StringComparison.Ordinal));

        if (matching != null)
        {
            RecordConfiguredEvent(matching);
            return;
        }

        if (!IsAnalyticsReady(out string reason))
        {
            SetStatus(reason, isWarning: true);
            return;
        }

        AnalyticsService.Instance.RecordEvent(eventName);
        SetStatus($"Recorded custom event '{eventName}'.");

        if (autoFlushOnRecord)
        {
            FlushEvents();
        }
    }

    public void RecordLevelStarted() => RecordCustomEvent("LevelStarted");
    public void RecordItemCollected() => RecordCustomEvent("ItemCollected");
    public void RecordLevelCompleted() => RecordCustomEvent("LevelCompleted");
    public void RecordLevelWin() => RecordCustomEvent("LevelWin");
    public void RecordLevelDied() => RecordCustomEvent("LevelDied");

    public void FlushEvents()
    {
        if (!IsAnalyticsReady(out string reason))
        {
            SetStatus($"Flush skipped: {reason}", isWarning: true);
            return;
        }

        AnalyticsService.Instance.Flush();
        SetStatus($"Flushed analytics events to server (UserID: {AnalyticsService.Instance.GetAnalyticsUserID()}).");
    }

    private static void AddParameter(CustomEvent customEvent, CustomEventParameter param, List<string> summaries)
    {
        switch (param.type)
        {
            case ParameterType.String:
                customEvent[param.key] = param.stringValue ?? string.Empty;
                summaries.Add($"{param.key}=\"{param.stringValue}\"");
                break;
            case ParameterType.Int:
                customEvent[param.key] = param.intValue;
                summaries.Add($"{param.key}={param.intValue}");
                break;
            case ParameterType.Float:
                customEvent[param.key] = param.floatValue;
                summaries.Add($"{param.key}={param.floatValue}");
                break;
            case ParameterType.Bool:
                customEvent[param.key] = param.boolValue;
                summaries.Add($"{param.key}={param.boolValue}");
                break;
        }
    }

    private void SetStatus(string message, bool isWarning = false)
    {
        LastStatusMessage = message;

        if (isWarning)
        {
            Debug.LogWarning($"[AnalyticsEventManager] {message}");
        }
        else
        {
            Debug.Log($"[AnalyticsEventManager] {message}");
        }

        StatusUpdated?.Invoke(message);
    }
}
