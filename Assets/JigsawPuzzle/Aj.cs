using HootyBird.JigsawPuzzleEngine.Gameplay;
using HootyBird.JigsawPuzzleEngine.Menu;
using HootyBird.JigsawPuzzleEngine.Model;
using HootyBird.JigsawPuzzleEngine.Repositories;
using HootyBird.JigsawPuzzleEngine.ScriptableObjects;
using HootyBird.JigsawPuzzleEngine.Services;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Auto-wiring juice system. Professional DOTween-quality animations
/// using coroutines + easing functions. Zero manual setup.
/// </summary>
public class Aj : MonoBehaviour
{
    static Aj instance;

    // Discovered references
    Puzzle puzzle;
    PuzzleOverlay puzzleOverlay;
    PuzzleProgressWidget progressWidget;
    Canvas gameplayCanvas;

    // Zoom references
    PuzzlePanel puzzlePanel;
    RectTransform puzzlePanelRT;
    ScrollRect puzzleScrollRect;
    float zoomMinVal, zoomMaxVal;
    float lastTapTime;
    Vector2 lastTapPos;
    bool zoomReady;
    bool zoomLocked; // locked during hint placement

    // Tracking sets (prevent double-wiring)
    readonly HashSet<int> wiredButtons = new HashSet<int>();
    readonly HashSet<int> wiredPieces = new HashSet<int>();
    readonly HashSet<int> animating = new HashSet<int>();

    // ======================== BOOTSTRAP ========================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("[Juice]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<Aj>();
    }

    void Start() => StartCoroutine(Init());

    IEnumerator Init()
    {
        yield return null; // Let all Awake/Start complete first

        // Find references (include inactive objects)
        puzzle = FindObjectOfType<Puzzle>(true);
        puzzleOverlay = FindObjectOfType<PuzzleOverlay>(true);
        progressWidget = FindObjectOfType<PuzzleProgressWidget>(true);

        // Find the gameplay canvas for floating text
        if (puzzle != null)
            gameplayCanvas = puzzle.GetComponentInParent<Canvas>();
        if (gameplayCanvas == null)
            gameplayCanvas = FindObjectOfType<Canvas>();

        // Wire buttons
        WireAllButtons();

        // Wire puzzle events (VISUAL ONLY — no gameplay modifications)
        if (puzzle != null)
        {
            puzzle.OnPuzzlePieceCreated += OnPieceCreated;
            puzzle.OnPuzzleInitialized += OnPuzzleReady;

            // Zoom: find PuzzlePanel and ScrollRect for scroll-wheel & double-tap zoom
            puzzlePanel = FindObjectOfType<PuzzlePanel>(true);
            if (puzzlePanel != null)
            {
                puzzlePanelRT = puzzlePanel.GetComponent<RectTransform>();
                puzzleScrollRect = puzzlePanel.GetComponentInParent<ScrollRect>();
                puzzle.OnPuzzleSizeUpdated += OnPuzzleSizeForZoom;
            }
        }

        // Wire puzzle complete celebration
        if (puzzleOverlay != null)
            puzzleOverlay.OnPuzzleComplete += OnPuzzleCompleted;

        // Wire hint button to lock zoom during placement
        var hintBtn = FindObjectOfType<HintButton>(true);
        if (hintBtn != null)
        {
            hintBtn.OnHintStarted += () =>
            {
                zoomLocked = true;
                var ppi = FindObjectOfType<PuzzlePanelInteraction>(true);
                if (ppi != null) ppi.SetState(false);
            };
            hintBtn.OnHintFinished += () =>
            {
                zoomLocked = false;
                var ppi = FindObjectOfType<PuzzlePanelInteraction>(true);
                if (ppi != null) ppi.SetState(true);
            };
        }

        // Periodically re-wire buttons (new overlays may activate)
        StartCoroutine(ButtonWatcher());
    }

    IEnumerator ButtonWatcher()
    {
        while (true)
        {
            yield return new WaitForSeconds(1.5f);
            WireAllButtons();
        }
    }

    // ======================== BUTTON JUICE ========================
    // Every button gets a satisfying scale punch on click.

    void WireAllButtons()
    {
        foreach (var btn in FindObjectsOfType<Button>(true))
        {
            int id = btn.GetInstanceID();
            if (wiredButtons.Contains(id)) continue;
            wiredButtons.Add(id);

            var t = btn.transform;
            btn.onClick.AddListener(() =>
            {
                if (t != null) StartCoroutine(PunchScale(t, 1.15f, 0.2f, EaseOutBack));
            });
        }
    }

    // ======================== PIECE JUICE ========================
    // Snap-to-board: big pop + floating "+1"
    // Snap-to-cluster: smaller satisfying pop
    // Rotate: quick squash-stretch

    void OnPuzzleReady(bool reinitialized)
    {
        // New puzzle loaded — re-wire any new buttons that appeared
        WireAllButtons();
    }

    void OnPieceCreated(PuzzlePiece piece)
    {
        int id = piece.GetInstanceID();
        if (wiredPieces.Contains(id)) return;
        wiredPieces.Add(id);

        piece.OnSnappedToPuzzleBoard += OnPieceSnappedToBoard;
        piece.OnSnappedToPuzzleCluster += OnPieceSnappedToCluster;
        piece.OnRotated += OnPieceRotated;
    }

    void OnPieceSnappedToBoard(PuzzlePiece piece, PuzzlePieceEventOrigin origin)
    {
        if (origin != PuzzlePieceEventOrigin.Player) return;

        // Big satisfying pop
        StartCoroutine(PunchScale(piece.transform, 1.3f, 0.35f, EaseOutElastic));

        // Floating "+1" text
        SpawnFloatingText(piece.transform.position, "+1", new Color(0.2f, 0.9f, 0.3f));

        // Pulse the progress widget
        if (progressWidget != null)
            StartCoroutine(PunchScale(progressWidget.transform, 1.2f, 0.25f, EaseOutBack));
    }

    void OnPieceSnappedToCluster(PuzzlePiece piece, PuzzlePieceEventOrigin origin)
    {
        if (origin != PuzzlePieceEventOrigin.Player) return;

        // Nice smaller pop
        StartCoroutine(PunchScale(piece.transform, 1.12f, 0.2f, EaseOutBack));
    }

    void OnPieceRotated(PuzzlePiece piece, PuzzlePieceEventOrigin origin)
    {
        if (origin != PuzzlePieceEventOrigin.Player) return;

        // Quick squash-stretch on rotation
        StartCoroutine(SquashStretch(piece.transform, 0.15f));
    }

    // ======================== PUZZLE COMPLETE ========================
    // Cascade pop → reference image reveal → completion overlay with buttons.

    GameObject completionOverlay;

    void OnPuzzleCompleted()
    {
        StartCoroutine(CelebrationCascade());
    }

    IEnumerator CelebrationCascade()
    {
        if (puzzle == null || puzzle.PuzzlePieces == null) yield break;

        var boardPieces = puzzle.PuzzlePieces
            .Where(p => p.State == PuzzlePieceState.Board)
            .OrderBy(p => p.transform.localPosition.x + p.transform.localPosition.y)
            .ToList();

        // Cascade pop each piece
        foreach (var piece in boardPieces)
        {
            if (piece != null && piece.transform != null)
                StartCoroutine(PunchScale(piece.transform, 1.15f, 0.3f, EaseOutBounce));
            yield return new WaitForSeconds(0.012f);
        }

        // Brief pause
        yield return new WaitForSeconds(0.6f);

        // Show completion screen
        ShowCompletionScreen();
    }

    void ShowCompletionScreen()
    {
        if (gameplayCanvas == null || puzzle == null) return;

        // Destroy old if exists
        if (completionOverlay != null) Destroy(completionOverlay);

        completionOverlay = new GameObject("CompletionOverlay");
        completionOverlay.transform.SetParent(gameplayCanvas.transform, false);
        completionOverlay.transform.SetAsLastSibling();

        // Full-screen container
        var rootRT = completionOverlay.AddComponent<RectTransform>();
        rootRT.anchorMin = Vector2.zero;
        rootRT.anchorMax = Vector2.one;
        rootRT.sizeDelta = Vector2.zero;

        // Semi-transparent dark background
        var bgImg = completionOverlay.AddComponent<Image>();
        bgImg.color = new Color(0f, 0f, 0f, 0f);
        bgImg.raycastTarget = true;

        // Fade in background
        StartCoroutine(FadeImage(bgImg, 0f, 0.85f, 0.5f));

        // ---- Reference Image ----
        var imgGO = new GameObject("RefImage");
        imgGO.transform.SetParent(completionOverlay.transform, false);
        var imgRT = imgGO.AddComponent<RectTransform>();
        imgRT.anchorMin = new Vector2(0.05f, 0.25f);
        imgRT.anchorMax = new Vector2(0.95f, 0.85f);
        imgRT.sizeDelta = Vector2.zero;

        var rawImg = imgGO.AddComponent<RawImage>();
        rawImg.texture = puzzle.PuzzleTexture;
        rawImg.uvRect = puzzle.PuzzleTextureRect;
        rawImg.color = new Color(1f, 1f, 1f, 0f);

        var fitter = imgGO.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        // Use uvRect-cropped dimensions for correct aspect ratio
        if (puzzle.PuzzleTexture != null)
        {
            Rect uv = puzzle.PuzzleTextureRect;
            float visibleW = puzzle.PuzzleTexture.width * uv.width;
            float visibleH = puzzle.PuzzleTexture.height * uv.height;
            fitter.aspectRatio = visibleW / Mathf.Max(visibleH, 0.001f);
        }
        else
            fitter.aspectRatio = 1f;

        // Fade + scale in reference image
        imgRT.localScale = Vector3.one * 0.8f;
        StartCoroutine(FadeRawImage(rawImg, 0f, 1f, 0.6f));
        StartCoroutine(ScaleTo(imgRT, Vector3.one * 0.8f, Vector3.one, 0.7f, EaseOutBack));

        // ---- "Completed!" title ----
        var titleGO = new GameObject("Title");
        titleGO.transform.SetParent(completionOverlay.transform, false);
        var titleRT = titleGO.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0f, 0.87f);
        titleRT.anchorMax = new Vector2(1f, 0.97f);
        titleRT.sizeDelta = Vector2.zero;

        var titleTmp = titleGO.AddComponent<TextMeshProUGUI>();
        titleTmp.text = "Puzzle Complete!";
        titleTmp.fontSize = 52;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = new Color(1f, 0.85f, 0.2f, 0f);
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.raycastTarget = false;
        titleTmp.enableWordWrapping = false;

        // Scale in title
        titleRT.localScale = Vector3.one * 0.5f;
        StartCoroutine(FadeTMP(titleTmp, 0f, 1f, 0.5f, 0.3f));
        StartCoroutine(ScaleTo(titleRT, Vector3.one * 0.5f, Vector3.one, 0.5f, EaseOutElastic));

        // ---- Buttons container ----
        var btnsGO = new GameObject("Buttons");
        btnsGO.transform.SetParent(completionOverlay.transform, false);
        var btnsRT = btnsGO.AddComponent<RectTransform>();
        btnsRT.anchorMin = new Vector2(0.1f, 0.05f);
        btnsRT.anchorMax = new Vector2(0.9f, 0.2f);
        btnsRT.sizeDelta = Vector2.zero;

        var hlg = btnsGO.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 30f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        // Home button
        CreateCompletionButton(btnsGO.transform, "Home", new Color(0.85f, 0.3f, 0.3f, 1f), () =>
        {
            AudioService.Instance.PlaySfx("menu-back", .4f);
            if (completionOverlay != null) Destroy(completionOverlay);

            var gmc = FindObjectOfType<GameplayMenuController>();
            if (gmc != null) gmc.OpenMainMenu();
        });

        // Next Puzzle button — same grid size as current puzzle
        CreateCompletionButton(btnsGO.transform, "Next Puzzle", new Color(0.2f, 0.75f, 0.35f, 1f), () =>
        {
            AudioService.Instance.PlaySfx("menu-click", .4f);
            if (completionOverlay != null) Destroy(completionOverlay);

            var gmc = FindObjectOfType<GameplayMenuController>();
            if (gmc != null)
            {
                // Get current grid size
                int curRows = 0, curCols = 0;
                if (gmc.CurrentPuzzle != null && gmc.CurrentPuzzle.puzzleData != null)
                {
                    curRows = gmc.CurrentPuzzle.puzzleData.rows;
                    curCols = gmc.CurrentPuzzle.puzzleData.columns;
                }

                // Find a random puzzle with a matching grid option
                var allPuzzles = DataHandler.Instance.CategoryRepository.Categories
                    .SelectMany(c => c.Category.Puzzles)
                    .ToList();

                PuzzleInfoObject match = null;
                PuzzleSettingsObject matchSettings = null;

                // Shuffle and find first match
                var shuffled = allPuzzles.OrderBy(_ => Random.value).ToList();
                foreach (var info in shuffled)
                {
                    var opt = info.Options.FirstOrDefault(o =>
                        o.PuzzleSettings.rows == curRows && o.PuzzleSettings.columns == curCols);
                    if (opt != null)
                    {
                        match = info;
                        matchSettings = opt;
                        break;
                    }
                }

                // Fallback: random puzzle, random option
                if (match == null)
                {
                    match = shuffled.First();
                    matchSettings = match.Options[Random.Range(0, match.Options.Count)];
                }

                gmc.StartPuzzle(new PuzzleSettingsPackage()
                {
                    puzzleTexture = match.PuzzleTexture,
                    puzzleId = match.Id,
                    seed = match.Seed,
                    puzzleSettings = matchSettings.PuzzleSettings,
                }, false);
            }
        });

        // Animate buttons in
        btnsRT.localScale = Vector3.one * 0.3f;
        StartCoroutine(ScaleTo(btnsRT, Vector3.one * 0.3f, Vector3.one, 0.5f, EaseOutBack));
    }

    void CreateCompletionButton(Transform parent, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        var btnGO = new GameObject(label);
        btnGO.transform.SetParent(parent, false);
        var btnRT = btnGO.AddComponent<RectTransform>();

        var btnImg = btnGO.AddComponent<Image>();
        btnImg.color = bgColor;

        // Rounded look — not possible without sprite, but solid color works fine
        var btn = btnGO.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = bgColor * 1.1f;
        colors.pressedColor = bgColor * 0.8f;
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        // Label text
        var txtGO = new GameObject("Label");
        txtGO.transform.SetParent(btnGO.transform, false);
        var txtRT = txtGO.AddComponent<RectTransform>();
        txtRT.anchorMin = Vector2.zero;
        txtRT.anchorMax = Vector2.one;
        txtRT.sizeDelta = Vector2.zero;

        var tmp = txtGO.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 36;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }

    // ======================== COMPLETION ANIMATION HELPERS ========================

    IEnumerator FadeImage(Image img, float from, float to, float dur)
    {
        float e = 0f;
        while (e < dur)
        {
            if (img == null) yield break;
            e += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(from, to, EaseOutQuad(Mathf.Clamp01(e / dur)));
            img.color = new Color(img.color.r, img.color.g, img.color.b, a);
            yield return null;
        }
    }

    IEnumerator FadeRawImage(RawImage img, float from, float to, float dur)
    {
        float e = 0f;
        while (e < dur)
        {
            if (img == null) yield break;
            e += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(from, to, EaseOutQuad(Mathf.Clamp01(e / dur)));
            img.color = new Color(1f, 1f, 1f, a);
            yield return null;
        }
    }

    IEnumerator FadeTMP(TMP_Text tmp, float from, float to, float dur, float delay = 0f)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        Color c = tmp.color;
        float e = 0f;
        while (e < dur)
        {
            if (tmp == null) yield break;
            e += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(from, to, EaseOutQuad(Mathf.Clamp01(e / dur)));
            tmp.color = new Color(c.r, c.g, c.b, a);
            yield return null;
        }
    }

    IEnumerator ScaleTo(Transform t, Vector3 from, Vector3 to, float dur, System.Func<float, float> ease)
    {
        float e = 0f;
        while (e < dur)
        {
            if (t == null) yield break;
            e += Time.unscaledDeltaTime;
            float p = ease(Mathf.Clamp01(e / dur));
            t.localScale = Vector3.LerpUnclamped(from, to, p);
            yield return null;
        }
        if (t != null) t.localScale = to;
    }

    // ======================== ANIMATION CORE ========================

    /// <summary>
    /// Scale punch: original → peak → original with easing.
    /// Prevents double-animation on the same transform.
    /// </summary>
    IEnumerator PunchScale(Transform t, float punchMultiplier, float duration,
        System.Func<float, float> ease)
    {
        if (t == null) yield break;

        int id = t.GetInstanceID();
        if (animating.Contains(id)) yield break;
        animating.Add(id);

        Vector3 original = t.localScale;
        Vector3 peak = original * punchMultiplier;
        float halfUp = duration * 0.3f;
        float halfDown = duration * 0.7f;

        // Scale UP (fast)
        float e = 0f;
        while (e < halfUp)
        {
            if (t == null) { animating.Remove(id); yield break; }
            e += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(e / halfUp);
            t.localScale = Vector3.LerpUnclamped(original, peak, EaseOutQuad(p));
            yield return null;
        }

        // Scale DOWN (with overshoot/bounce via ease)
        e = 0f;
        while (e < halfDown)
        {
            if (t == null) { animating.Remove(id); yield break; }
            e += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(e / halfDown);
            t.localScale = Vector3.LerpUnclamped(peak, original, ease(p));
            yield return null;
        }

        if (t != null) t.localScale = original;
        animating.Remove(id);
    }

    /// <summary>
    /// Quick squash-stretch effect for rotation feedback.
    /// </summary>
    IEnumerator SquashStretch(Transform t, float duration)
    {
        if (t == null) yield break;

        int id = t.GetInstanceID();
        if (animating.Contains(id)) yield break;
        animating.Add(id);

        Vector3 original = t.localScale;
        Vector3 squash = new Vector3(original.x * 1.15f, original.y * 0.88f, original.z);
        Vector3 stretch = new Vector3(original.x * 0.92f, original.y * 1.1f, original.z);

        float third = duration / 3f;

        // Squash
        float e = 0f;
        while (e < third)
        {
            if (t == null) { animating.Remove(id); yield break; }
            e += Time.unscaledDeltaTime;
            t.localScale = Vector3.Lerp(original, squash, EaseOutQuad(e / third));
            yield return null;
        }
        // Stretch
        e = 0f;
        while (e < third)
        {
            if (t == null) { animating.Remove(id); yield break; }
            e += Time.unscaledDeltaTime;
            t.localScale = Vector3.Lerp(squash, stretch, EaseOutQuad(e / third));
            yield return null;
        }
        // Settle
        e = 0f;
        while (e < third)
        {
            if (t == null) { animating.Remove(id); yield break; }
            e += Time.unscaledDeltaTime;
            t.localScale = Vector3.Lerp(stretch, original, EaseOutBack(e / third));
            yield return null;
        }

        if (t != null) t.localScale = original;
        animating.Remove(id);
    }

    // ======================== FLOATING TEXT ========================

    void SpawnFloatingText(Vector3 worldPos, string text, Color color)
    {
        if (gameplayCanvas == null) return;

        var go = new GameObject("FloatText");
        go.transform.SetParent(gameplayCanvas.transform, false);
        go.transform.SetAsLastSibling();

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = 48;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        tmp.enableWordWrapping = false;

        // Position at piece's screen location
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(200f, 80f);

        Camera cam = gameplayCanvas.worldCamera;
        if (cam == null) cam = Camera.main;
        if (cam != null)
        {
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(cam, worldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                gameplayCanvas.transform as RectTransform,
                screenPos, cam, out Vector2 localPos);
            rt.anchoredPosition = localPos;
        }

        StartCoroutine(FloatAndFade(go, 0.9f, 120f));
    }

    IEnumerator FloatAndFade(GameObject go, float duration, float floatDist)
    {
        if (go == null) yield break;

        var rt = go.GetComponent<RectTransform>();
        var tmp = go.GetComponent<TMP_Text>();
        Vector2 start = rt.anchoredPosition;
        Color startColor = tmp.color;

        float e = 0f;
        while (e < duration)
        {
            if (go == null) yield break;
            e += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(e / duration);

            // Float upward
            rt.anchoredPosition = start + Vector2.up * (floatDist * EaseOutQuad(p));
            // Scale up slightly then settle
            float s = 1f + 0.3f * (1f - Mathf.Abs(2f * p - 1f));
            rt.localScale = Vector3.one * s;
            // Fade out in last 40%
            float alpha = p < 0.6f ? 1f : 1f - EaseInQuad((p - 0.6f) / 0.4f);
            tmp.color = new Color(startColor.r, startColor.g, startColor.b, alpha);

            yield return null;
        }

        Destroy(go);
    }

    // ======================== EASING FUNCTIONS ========================
    // Same math as DOTween — professional-grade easing curves.

    static float EaseOutQuad(float t) => 1f - (1f - t) * (1f - t);
    static float EaseInQuad(float t) => t * t;

    static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    static float EaseOutElastic(float t)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
    }

    static float EaseOutBounce(float t)
    {
        if (t < 1f / 2.75f) return 7.5625f * t * t;
        if (t < 2f / 2.75f) { t -= 1.5f / 2.75f; return 7.5625f * t * t + 0.75f; }
        if (t < 2.5f / 2.75f) { t -= 2.25f / 2.75f; return 7.5625f * t * t + 0.9375f; }
        t -= 2.625f / 2.75f;
        return 7.5625f * t * t + 0.984375f;
    }

    static float EaseInOutCubic(float t)
    {
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }

    // ======================== ZOOM (SCROLL WHEEL + DOUBLE TAP) ========================

    void OnPuzzleSizeForZoom()
    {
        if (puzzlePanelRT == null || puzzleScrollRect == null) return;
        var scrollRT = puzzleScrollRect.GetComponent<RectTransform>();
        var puzzleSize = new Vector2(
            puzzle.RectTransform.rect.width + puzzle.PuzzlePieceRectSize * 0.5f,
            puzzle.RectTransform.rect.height + puzzle.PuzzlePieceRectSize * 0.5f);

        // Always fit width (matches PuzzlePanel change)
        zoomMinVal = scrollRT.rect.width / puzzleSize.x;

        float zoomRef = puzzleSize.x / (10f * puzzle.PuzzlePieceRectSize);
        zoomMaxVal = zoomMinVal * 2f * zoomRef; // matches prefab maxZoomMultiplier=2
        zoomReady = true;
    }

    void Update()
    {
        if (!zoomReady || puzzlePanelRT == null || zoomLocked) return;

        // --- Scroll wheel zoom (new Input System) ---
        var mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                Vector2 mousePos = mouse.position.ReadValue();
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    puzzlePanelRT, mousePos, Camera.main, out Vector2 localPoint))
                {
                    float prev = puzzlePanelRT.localScale.x;
                    float speed = Mathf.Min(Screen.width, Screen.height);
                    float delta = scroll * 8f / speed * 0.1f;
                    float next = Mathf.Clamp(prev + delta, zoomMinVal, zoomMaxVal);
                    puzzlePanelRT.localScale = new Vector3(next, next, 1f);
                    puzzlePanelRT.anchoredPosition += -localPoint * (next - prev);
                }
            }
        }

        // --- Double-tap / double-click to toggle zoom ---
        bool tapped = false;
        Vector2 tapPos = Vector2.zero;

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            tapped = true;
            tapPos = mouse.position.ReadValue();
        }
        else
        {
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                tapped = true;
                tapPos = touch.primaryTouch.position.ReadValue();
            }
        }

        if (tapped)
        {
            float now = Time.unscaledTime;
            if (now - lastTapTime < 0.3f && Vector2.Distance(tapPos, lastTapPos) < 60f)
            {
                float cur = puzzlePanelRT.localScale.x;
                float targetZoom = cur > zoomMinVal * 1.3f ? zoomMinVal : Mathf.Min(zoomMinVal * 2.5f, zoomMaxVal);
                StartCoroutine(SmoothZoom(tapPos, targetZoom, 0.25f));
                lastTapTime = 0;
            }
            else
            {
                lastTapTime = now;
                lastTapPos = tapPos;
            }
        }
    }

    IEnumerator SmoothZoom(Vector2 screenPos, float targetZoom, float duration)
    {
        if (puzzlePanelRT == null) yield break;

        // Disable scroll rect during animated zoom
        if (puzzleScrollRect != null) puzzleScrollRect.enabled = false;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            puzzlePanelRT, screenPos, Camera.main, out Vector2 localPoint);

        float startZoom = puzzlePanelRT.localScale.x;
        Vector2 startPos = puzzlePanelRT.anchoredPosition;
        // Target pos: if zooming to min, center; otherwise zoom toward tap point
        Vector2 targetPos = targetZoom <= zoomMinVal * 1.1f
            ? Vector2.zero
            : startPos + -localPoint * (targetZoom - startZoom);

        float t = 0;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float e = EaseOutQuad(Mathf.Clamp01(t));
            float z = Mathf.Lerp(startZoom, targetZoom, e);
            puzzlePanelRT.localScale = new Vector3(z, z, 1f);
            puzzlePanelRT.anchoredPosition = Vector2.Lerp(startPos, targetPos, e);
            yield return null;
        }

        puzzlePanelRT.localScale = new Vector3(targetZoom, targetZoom, 1f);
        puzzlePanelRT.anchoredPosition = targetPos;

        if (puzzleScrollRect != null) puzzleScrollRect.enabled = true;
    }

    // ======================== CLEANUP ========================

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
