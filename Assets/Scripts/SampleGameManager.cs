using System.Collections.Generic;
using TMPro;
using Unity.Services.Analytics;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.UnityConsent;

public class SampleGameManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AnalyticsEventManager analyticsManager;
    [SerializeField] private bool buildRuntimeDebugPanel = true;

    [Header("UI Style")]
    [SerializeField] private int panelCornerRadius = 24;
    [SerializeField] private int buttonCornerRadius = 14;

    private TextMeshProUGUI consentText;
    private RectTransform panelTransform;
    private GameObject sceneConsentPanel;
    private Sprite panelRoundedSprite;
    private Sprite buttonRoundedSprite;
    private readonly List<Texture2D> generatedTextures = new List<Texture2D>();
    private readonly List<Sprite> generatedSprites = new List<Sprite>();
    private ServicesInitializationState lastKnownServiceState = (ServicesInitializationState)(-1);
    private bool uiBuilt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureRuntimeSetup()
    {
        if (FindFirstObjectByType<SampleGameManager>() == null)
        {
            GameObject managerObject = new GameObject("SampleGameManager");
            managerObject.AddComponent<SampleGameManager>();
        }
    }

    private void Awake()
    {
        if (analyticsManager == null)
        {
            analyticsManager = FindFirstObjectByType<AnalyticsEventManager>();
        }

        if (analyticsManager == null)
        {
            analyticsManager = gameObject.AddComponent<AnalyticsEventManager>();
        }
    }

    private void OnEnable()
    {
        EndUserConsent.consentStateChanged += OnConsentStateChanged;
        if (analyticsManager != null)
        {
            analyticsManager.StatusUpdated += OnAnalyticsStatusUpdated;
        }
    }

    private void OnDisable()
    {
        EndUserConsent.consentStateChanged -= OnConsentStateChanged;
        if (analyticsManager != null)
        {
            analyticsManager.StatusUpdated -= OnAnalyticsStatusUpdated;
        }
    }

    private void Start()
    {
        if (buildRuntimeDebugPanel && !uiBuilt)
        {
            BuildDebugPanel();
        }

        SyncPanelVisibility();
        RefreshStatusLabels();
    }

    private void OnDestroy()
    {
        foreach (Sprite sprite in generatedSprites)
        {
            if (sprite != null)
            {
                Destroy(sprite);
            }
        }

        foreach (Texture2D texture in generatedTextures)
        {
            if (texture != null)
            {
                Destroy(texture);
            }
        }

        generatedSprites.Clear();
        generatedTextures.Clear();
    }

    private void Update()
    {
        SyncPanelVisibility();

        if (consentText != null && UnityServices.State != lastKnownServiceState)
        {
            RefreshStatusLabels();
        }
    }

    public void TriggerEventByIndex(int index)
    {
        analyticsManager.RecordConfiguredEvent(index);
    }

    public void FlushEventsNow()
    {
        analyticsManager.FlushEvents();
    }

    public void GrantConsent()
    {
        ConsentState consent = EndUserConsent.GetConsentState();
        consent.AnalyticsIntent = ConsentStatus.Granted;
        EndUserConsent.SetConsentState(consent);
        HideSceneConsentPanelIfPresent();
        Debug.Log("[SampleGameManager] Analytics consent granted.");
        RefreshStatusLabels();
    }

    public void ResetConsent()
    {
        ConsentState consent = EndUserConsent.GetConsentState();
        consent.AnalyticsIntent = ConsentStatus.Unspecified;
        EndUserConsent.SetConsentState(consent);
        ShowSceneConsentPanelIfPresent();
        Debug.Log("[SampleGameManager] Analytics consent reset to Unspecified.");
        RefreshStatusLabels();
    }

    private void OnConsentStateChanged(ConsentState _)
    {
        RefreshStatusLabels();
    }

    private void OnAnalyticsStatusUpdated(string _)
    {
        RefreshStatusLabels();
    }

    private void RefreshStatusLabels()
    {
        if (consentText == null)
        {
            return;
        }

        ConsentStatus consent = EndUserConsent.GetConsentState().AnalyticsIntent;
        ServicesInitializationState serviceState = UnityServices.State;
        lastKnownServiceState = serviceState;

        string userId = "Pending";
        if (serviceState == ServicesInitializationState.Initialized)
        {
            string analyticsId = AnalyticsService.Instance.GetAnalyticsUserID();
            userId = string.IsNullOrEmpty(analyticsId) ? "Waiting for consent" : analyticsId;
        }

        consentText.text = $"Services: {serviceState} | Consent: {consent}\nUserID: {userId}";
    }

    private void BuildDebugPanel()
    {
        Canvas canvas = EnsureCanvasAndEventSystem();

        panelRoundedSprite = CreateRoundedRectSprite(panelCornerRadius);
        buttonRoundedSprite = CreateRoundedRectSprite(buttonCornerRadius);

        GameObject panelObject = new GameObject("AnalyticsEventPanel");
        panelObject.transform.SetParent(canvas.transform, false);

        // Center the card in the middle of the screen.
        panelTransform = panelObject.AddComponent<RectTransform>();
        panelTransform.anchorMin = new Vector2(0.5f, 0.5f);
        panelTransform.anchorMax = new Vector2(0.5f, 0.5f);
        panelTransform.pivot = new Vector2(0.5f, 0.5f);
        panelTransform.anchoredPosition = Vector2.zero;
        panelTransform.sizeDelta = new Vector2(500f, 0f);

        UnityEngine.UI.Image panelImage = panelObject.AddComponent<UnityEngine.UI.Image>();
        panelImage.sprite = panelRoundedSprite;
        panelImage.type = UnityEngine.UI.Image.Type.Sliced;
        panelImage.color = new Color(0.11f, 0.13f, 0.18f, 0.96f);
        panelImage.raycastTarget = true;

        VerticalLayoutGroup layout = panelObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 24, 24);
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = panelObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        consentText = CreateText(panelTransform, "ConsentText", "Services: Initializing...", 15f, FontStyles.Normal, new Color(0.78f, 0.86f, 0.96f), 42f, TextAlignmentOptions.Center);

        IReadOnlyList<AnalyticsEventManager.CustomEventConfig> events = analyticsManager.CustomEvents;
        for (int i = 0; i < events.Count; i++)
        {
            int capturedIndex = i;
            AnalyticsEventManager.CustomEventConfig cfg = events[i];
            string label = string.IsNullOrWhiteSpace(cfg.buttonLabel) ? $"Send {cfg.eventName}" : cfg.buttonLabel;
            CreateButton(panelTransform, $"EventButton_{cfg.eventName}", label, Color.white, buttonRoundedSprite, () =>
            {
                TriggerEventByIndex(capturedIndex);
            });
        }

        CreateButton(panelTransform, "FlushButton", "Flush Events to Server", Color.white, buttonRoundedSprite, FlushEventsNow);

        GameObject consentRow = new GameObject("ConsentButtonsRow");
        consentRow.transform.SetParent(panelTransform, false);
        RectTransform rowRect = consentRow.AddComponent<RectTransform>();
        HorizontalLayoutGroup rowLayout = consentRow.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 12f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = false;

        LayoutElement rowElement = consentRow.AddComponent<LayoutElement>();
        rowElement.preferredHeight = 44f;

        CreateButton(rowRect, "GrantConsentButton", "Grant Consent", Color.white, buttonRoundedSprite, GrantConsent, 44f);
        CreateButton(rowRect, "ResetConsentButton", "Reset Consent", Color.white, buttonRoundedSprite, ResetConsent, 44f);

        // Track existing ConsentPanel so both centered panels never overlap.
        Transform existingConsentPanel = canvas.transform.Find("ConsentPanel");
        if (existingConsentPanel != null)
        {
            sceneConsentPanel = existingConsentPanel.gameObject;
            existingConsentPanel.SetAsLastSibling();
        }

        uiBuilt = true;
    }

    private void SyncPanelVisibility()
    {
        if (panelTransform == null)
        {
            return;
        }

        bool shouldShow = sceneConsentPanel == null || !sceneConsentPanel.activeSelf;
        if (panelTransform.gameObject.activeSelf != shouldShow)
        {
            panelTransform.gameObject.SetActive(shouldShow);
        }
    }

    private Sprite CreateRoundedRectSprite(int cornerRadius)
    {
        int radius = Mathf.Max(2, cornerRadius);
        int size = radius * 2 + 16;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float minCenter = radius;
        float maxCenter = size - 1 - radius;
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float clampedX = Mathf.Clamp(x, minCenter, maxCenter);
                float clampedY = Mathf.Clamp(y, minCenter, maxCenter);
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(clampedX, clampedY));
                float alpha = Mathf.Clamp01(radius + 0.5f - distance);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        Vector4 border = new Vector4(radius, radius, radius, radius);
        Sprite sprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            border);

        generatedTextures.Add(texture);
        generatedSprites.Add(sprite);
        return sprite;
    }

    private Canvas EnsureCanvasAndEventSystem()
    {
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObject = new GameObject("Canvas");
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();
        }

        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
        }

        return canvas;
    }

    private static TextMeshProUGUI CreateText(
        Transform parent,
        string name,
        string initialText,
        float fontSize,
        FontStyles fontStyle,
        Color color,
        float preferredHeight,
        TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        textObject.AddComponent<RectTransform>();

        LayoutElement layoutElement = textObject.AddComponent<LayoutElement>();
        layoutElement.preferredHeight = preferredHeight;

        TextMeshProUGUI tmp = textObject.AddComponent<TextMeshProUGUI>();
        tmp.text = initialText;
        tmp.fontSize = fontSize;
        tmp.fontStyle = fontStyle;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;

        return tmp;
    }

    private static void CreateButton(
        Transform parent,
        string name,
        string label,
        Color backgroundColor,
        Sprite roundedSprite,
        UnityEngine.Events.UnityAction onClick,
        float height = 46f)
    {
        GameObject buttonObject = new GameObject(name);
        buttonObject.transform.SetParent(parent, false);
        buttonObject.AddComponent<RectTransform>();

        LayoutElement layoutElement = buttonObject.AddComponent<LayoutElement>();
        layoutElement.preferredHeight = height;

        UnityEngine.UI.Image image = buttonObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = roundedSprite;
        image.type = UnityEngine.UI.Image.Type.Sliced;
        image.color = backgroundColor;
        image.raycastTarget = true;

        UnityEngine.UI.Button button = buttonObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(buttonObject.transform, false);
        RectTransform labelRect = labelObject.AddComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(10f, 4f);
        labelRect.offsetMax = new Vector2(-10f, -4f);

        TextMeshProUGUI tmp = labelObject.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 18f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(0.15f, 0.17f, 0.22f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }

    private static void HideSceneConsentPanelIfPresent()
    {
        Canvas canvas = FindFirstObjectByType<Canvas>();
        Transform consentPanel = canvas != null ? canvas.transform.Find("ConsentPanel") : null;
        if (consentPanel != null)
        {
            consentPanel.gameObject.SetActive(false);
        }
    }

    private static void ShowSceneConsentPanelIfPresent()
    {
        Canvas canvas = FindFirstObjectByType<Canvas>();
        Transform consentPanel = canvas != null ? canvas.transform.Find("ConsentPanel") : null;
        if (consentPanel != null)
        {
            consentPanel.gameObject.SetActive(true);
            consentPanel.SetAsLastSibling();
        }
    }
}
