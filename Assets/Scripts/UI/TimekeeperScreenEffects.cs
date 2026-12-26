using System.Collections;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Full-screen procedural UI overlays for Boss #1: The Timekeeper's 3 signature moves:
    /// - Time Stop: Desaturated cool slate-monochrome veil + giant translucent golden Roman clock dial + vignette.
    /// - Time Rewind: Warm amber-orange tint + scanlines + counter-clockwise corner gears + sweeping '<<' rewind ring.
    /// - Time Skip: Crisp razor edge pulse for instant eye lock when the ball snaps back into reality.
    /// </summary>
    public class TimekeeperScreenEffects : MonoBehaviour
    {
        public static TimekeeperScreenEffects Instance { get; private set; }

        private CanvasGroup timeStopGroup;
        private RectTransform timeStopDialRect;
        private UnityEngine.UI.Image timeStopFrostRim;

        private CanvasGroup timeRewindGroup;
        private RectTransform rewindRingRect;
        private RectTransform rewindGearTopLeft;
        private RectTransform rewindGearBotRight;
        private UnityEngine.UI.RawImage rewindScanlines;

        private UnityEngine.UI.Image skipSnapImage;

        private float targetStopAlpha;
        private float targetRewindAlpha;
        private float stopAlpha;
        private float rewindAlpha;
        private Coroutine skipSnapRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            BuildOverlaysIfNeeded();
        }

        public void BuildOverlaysIfNeeded()
        {
            if (timeStopGroup != null) return;
            Transform canvasRoot = null;
            if (UIManager.Instance != null)
            {
                if (UIManager.Instance.hudPanel != null) canvasRoot = UIManager.Instance.hudPanel.transform.parent;
                else if (UIManager.Instance.titlePanel != null) canvasRoot = UIManager.Instance.titlePanel.transform.parent;
            }
            if (canvasRoot == null)
            {
                Canvas c = FindAnyObjectByType<Canvas>();
                if (c != null) canvasRoot = c.transform;
            }
            if (canvasRoot == null) return;

            GameObject root = new GameObject("TimekeeperScreenEffects", typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            var rootRt = root.GetComponent<RectTransform>();
            StretchFull(rootRt);

            // Place behind HUD/Pause/Fade so menus stay crisp & readable
            if (UIManager.Instance != null && UIManager.Instance.hudPanel != null && UIManager.Instance.hudPanel.transform.parent == canvasRoot)
                root.transform.SetSiblingIndex(Mathf.Max(0, UIManager.Instance.hudPanel.transform.GetSiblingIndex()));

            BuildTimeStopLayer(root.transform);
            BuildTimeRewindLayer(root.transform);
            BuildTimeSkipLayer(root.transform);
        }

        public void SetTimeStopActive(bool active, bool playerFrozen = false)
        {
            BuildOverlaysIfNeeded();
            targetStopAlpha = active ? 1f : 0f;
            if (timeStopFrostRim != null)
                timeStopFrostRim.color = playerFrozen
                    ? Palette.WithAlpha(Palette.FrostIce, 0.34f)
                    : Palette.WithAlpha(Palette.GiltAccent, 0.24f);
        }

        public void SetTimeRewindActive(bool active)
        {
            BuildOverlaysIfNeeded();
            targetRewindAlpha = active ? 1f : 0f;
        }

        public void TriggerTimeSkipPulse()
        {
            TriggerSnapPulse(new Color(1f, 0.94f, 0.72f, 1f));
        }

        public void TriggerBackSnapPulse()
        {
            TriggerSnapPulse(new Color(1f, 0.56f, 0.18f, 1f));
        }

        private void TriggerSnapPulse(Color pulseColor)
        {
            BuildOverlaysIfNeeded();
            if (skipSnapImage == null || !gameObject.activeInHierarchy) return;
            if (skipSnapRoutine != null) StopCoroutine(skipSnapRoutine);
            skipSnapRoutine = StartCoroutine(SkipPulseCoroutine(pulseColor));
        }

        public void ClearAllFilters()
        {
            targetStopAlpha = 0f;
            targetRewindAlpha = 0f;
            stopAlpha = 0f;
            rewindAlpha = 0f;
            if (timeStopGroup != null) { timeStopGroup.alpha = 0f; timeStopGroup.gameObject.SetActive(false); }
            if (timeRewindGroup != null) { timeRewindGroup.alpha = 0f; timeRewindGroup.gameObject.SetActive(false); }
            if (skipSnapImage != null) skipSnapImage.gameObject.SetActive(false);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (timeStopGroup != null)
            {
                stopAlpha = Mathf.MoveTowards(stopAlpha, targetStopAlpha, dt * (targetStopAlpha > stopAlpha ? 9f : 7f));
                timeStopGroup.alpha = stopAlpha;
                bool vis = stopAlpha > 0.005f;
                if (timeStopGroup.gameObject.activeSelf != vis)
                    timeStopGroup.gameObject.SetActive(vis);
                if (vis && timeStopDialRect != null)
                {
                    // Gentle monumental lock-in scale when Time Stop slams in
                    float s = Mathf.Lerp(1.08f, 1.0f, stopAlpha);
                    timeStopDialRect.localScale = Vector3.one * s;
                }
            }

            if (timeRewindGroup != null)
            {
                rewindAlpha = Mathf.MoveTowards(rewindAlpha, targetRewindAlpha, dt * (targetRewindAlpha > rewindAlpha ? 10f : 8f));
                timeRewindGroup.alpha = rewindAlpha;
                bool vis = rewindAlpha > 0.005f;
                if (timeRewindGroup.gameObject.activeSelf != vis)
                    timeRewindGroup.gameObject.SetActive(vis);
                if (vis)
                {
                    // Counter-clockwise spinning gears & sweeping rewind ring!
                    if (rewindRingRect != null) rewindRingRect.Rotate(0f, 0f, 95f * dt);
                    if (rewindGearTopLeft != null) rewindGearTopLeft.Rotate(0f, 0f, 115f * dt);
                    if (rewindGearBotRight != null) rewindGearBotRight.Rotate(0f, 0f, -130f * dt);
                    if (rewindScanlines != null)
                    {
                        Rect uv = rewindScanlines.uvRect;
                        uv.y = (uv.y - dt * 1.4f) % 1f;
                        rewindScanlines.uvRect = uv;
                    }
                }
            }
        }

        private IEnumerator SkipPulseCoroutine(Color pulseColor)
        {
            skipSnapImage.gameObject.SetActive(true);
            float t = 0f;
            const float dur = 0.22f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float a = Mathf.Lerp(0.45f, 0f, t / dur);
                skipSnapImage.color = new Color(pulseColor.r, pulseColor.g, pulseColor.b, a);
                yield return null;
            }
            skipSnapImage.gameObject.SetActive(false);
            skipSnapRoutine = null;
        }

        // -------------------------------------------------------------------
        // LAYER 1: TIME STOP (Cool Slate Monochrome + Giant Translucent Golden Roman Clock Dial)
        // -------------------------------------------------------------------
        private void BuildTimeStopLayer(Transform parent)
        {
            GameObject go = new GameObject("TimeStopOverlay", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            timeStopGroup = go.GetComponent<CanvasGroup>();
            timeStopGroup.blocksRaycasts = false;
            timeStopGroup.interactable = false;
            timeStopGroup.alpha = 0f;

            // Desaturated Prussian-slate chronostasis veil
            GameObject tint = new GameObject("MonochromeVeil", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            tint.transform.SetParent(go.transform, false);
            StretchFull(tint.GetComponent<RectTransform>());
            var tintImg = tint.GetComponent<UnityEngine.UI.Image>();
            tintImg.color = new Color(0.08f, 0.14f, 0.24f, 0.42f);
            tintImg.raycastTarget = false;

            // Heavy vignette + frozen edge rim
            GameObject rim = new GameObject("FrozenVignette", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            rim.transform.SetParent(go.transform, false);
            StretchFull(rim.GetComponent<RectTransform>());
            timeStopFrostRim = rim.GetComponent<UnityEngine.UI.Image>();
            timeStopFrostRim.sprite = MakeSprite(GenerateVignetteTexture(256));
            timeStopFrostRim.color = Palette.WithAlpha(Palette.FrostIce, 0.34f);
            timeStopFrostRim.raycastTarget = false;

            // Giant Golden Translucent Roman-Numeral Clock Dial framing the entire viewport!
            GameObject dial = new GameObject("ClockDialFrame", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            dial.transform.SetParent(go.transform, false);
            timeStopDialRect = dial.GetComponent<RectTransform>();
            timeStopDialRect.anchorMin = new Vector2(0.5f, 0.5f);
            timeStopDialRect.anchorMax = new Vector2(0.5f, 0.5f);
            timeStopDialRect.sizeDelta = new Vector2(980f, 980f);
            var dialImg = dial.GetComponent<UnityEngine.UI.RawImage>();
            dialImg.texture = GenerateGoldenClockDialTexture(512);
            dialImg.color = new Color(0.98f, 0.84f, 0.48f, 0.72f);
            dialImg.raycastTarget = false;

            go.SetActive(false);
        }

        // -------------------------------------------------------------------
        // LAYER 2: TIME REWIND (Warm Amber-Orange Tint + Scanlines + Counter-Clockwise Gears & Ring)
        // -------------------------------------------------------------------
        private void BuildTimeRewindLayer(Transform parent)
        {
            GameObject go = new GameObject("TimeRewindOverlay", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            timeRewindGroup = go.GetComponent<CanvasGroup>();
            timeRewindGroup.blocksRaycasts = false;
            timeRewindGroup.interactable = false;
            timeRewindGroup.alpha = 0f;

            // Warm Amber-Orange Sepia Wash (strictly orange per user design — crisp & readable!)
            GameObject tint = new GameObject("OrangeRewindVeil", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            tint.transform.SetParent(go.transform, false);
            StretchFull(tint.GetComponent<RectTransform>());
            var tintImg = tint.GetComponent<UnityEngine.UI.Image>();
            tintImg.color = new Color(0.92f, 0.44f, 0.12f, 0.15f);
            tintImg.raycastTarget = false;

            // Warm orange edge vignette
            GameObject vig = new GameObject("OrangeVignette", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            vig.transform.SetParent(go.transform, false);
            StretchFull(vig.GetComponent<RectTransform>());
            var vigImg = vig.GetComponent<UnityEngine.UI.Image>();
            vigImg.sprite = MakeSprite(GenerateVignetteTexture(256));
            vigImg.color = new Color(0.85f, 0.35f, 0.08f, 0.44f);
            vigImg.raycastTarget = false;

            // Subtle scrolling warm scanlines
            GameObject scan = new GameObject("RewindScanlines", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            scan.transform.SetParent(go.transform, false);
            StretchFull(scan.GetComponent<RectTransform>());
            rewindScanlines = scan.GetComponent<UnityEngine.UI.RawImage>();
            rewindScanlines.texture = GenerateScanlineTexture();
            rewindScanlines.uvRect = new Rect(0f, 0f, 1f, 36f);
            rewindScanlines.color = new Color(1f, 0.68f, 0.24f, 0.12f);
            rewindScanlines.raycastTarget = false;

            // Sweeping Counter-Clockwise Circular Rewind Arc with '<<' Chevrons!
            GameObject ring = new GameObject("RewindArcRing", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            ring.transform.SetParent(go.transform, false);
            rewindRingRect = ring.GetComponent<RectTransform>();
            rewindRingRect.anchorMin = new Vector2(0.5f, 0.5f);
            rewindRingRect.anchorMax = new Vector2(0.5f, 0.5f);
            rewindRingRect.sizeDelta = new Vector2(920f, 920f);
            var ringImg = ring.GetComponent<UnityEngine.UI.RawImage>();
            ringImg.texture = GenerateRewindArcTexture(512);
            ringImg.color = new Color(1f, 0.72f, 0.26f, 0.82f);
            ringImg.raycastTarget = false;

            // Translucent Brass Corner Gears spinning backward (Top-Left & Bottom-Right!)
            Texture2D gearTex = GenerateGearOverlayTexture(256);
            rewindGearTopLeft = CreateCornerGear(go.transform, "GearTopLeft", new Vector2(0f, 1f), new Vector2(60f, -60f), 340f, gearTex);
            rewindGearBotRight = CreateCornerGear(go.transform, "GearBotRight", new Vector2(1f, 0f), new Vector2(-60f, 60f), 340f, gearTex);

            go.SetActive(false);
        }

        private void BuildTimeSkipLayer(Transform parent)
        {
            GameObject go = new GameObject("TimeSkipEdgeSnap", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            skipSnapImage = go.GetComponent<UnityEngine.UI.Image>();
            skipSnapImage.sprite = MakeSprite(GenerateVignetteTexture(256));
            skipSnapImage.color = new Color(1f, 0.94f, 0.72f, 0f);
            skipSnapImage.raycastTarget = false;
            go.SetActive(false);
        }

        private RectTransform CreateCornerGear(Transform parent, string name, Vector2 anchor, Vector2 offset, float size, Texture2D tex)
        {
            GameObject g = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            g.transform.SetParent(parent, false);
            var rt = g.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(size, size);
            var img = g.GetComponent<UnityEngine.UI.RawImage>();
            img.texture = tex;
            img.color = new Color(1f, 0.66f, 0.22f, 0.50f);
            img.raycastTarget = false;
            return rt;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Sprite MakeSprite(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        // -------------------------------------------------------------------
        // Procedural Crisp High-Contrast Overlay Textures
        // -------------------------------------------------------------------
        private static Texture2D GenerateVignetteTexture(int sz)
        {
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x / (float)(sz - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.SmoothStep(0.52f, 1.32f, d);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateScanlineTexture()
        {
            Texture2D tex = new Texture2D(4, 8, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;
            for (int y = 0; y < 8; y++)
            {
                float a = (y < 2) ? 0.65f : 0f;
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateGoldenClockDialTexture(int sz)
        {
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;

            for (int y = 0; y < sz; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float a = 0f;

                    // Outer & inner concentric golden bezel tracks
                    if (Mathf.Abs(r - 0.94f) < 0.016f) a = 1f;
                    else if (Mathf.Abs(r - 0.78f) < 0.012f) a = 0.85f;
                    else if (Mathf.Abs(r - 0.86f) < 0.075f) a = 0.14f; // Subtle ring fill

                    // 12 bold radial Roman hour ticks + 60 fine minute ticks
                    float hWave = Mathf.Abs(Mathf.Sin(ang * 6f));
                    if (r >= 0.78f && r <= 0.94f && hWave < 0.055f)
                        a = Mathf.Max(a, 0.95f);

                    float mWave = Mathf.Abs(Mathf.Sin(ang * 30f));
                    if (r >= 0.90f && r <= 0.94f && mWave < 0.14f)
                        a = Mathf.Max(a, 0.65f);

                    // 4 Cardinal diamond markers at XII, III, VI, IX
                    float cardWave = Mathf.Abs(Mathf.Sin(ang * 2f));
                    if (r >= 0.74f && r <= 0.97f && cardWave < 0.045f)
                        a = Mathf.Max(a, 1f);

                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateRewindArcTexture(int sz)
        {
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;

            for (int y = 0; y < sz; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float a = 0f;

                    // Twin sweeping concentric rewind rings with crisp motion gaps
                    float gap1 = Mathf.Sin(ang * 2f);
                    if (Mathf.Abs(r - 0.88f) < 0.012f && gap1 > -0.65f)
                        a = Mathf.Clamp01((gap1 + 0.65f) * 0.8f);
                    float gap2 = Mathf.Cos(ang * 2f);
                    if (Mathf.Abs(r - 0.83f) < 0.008f && gap2 > -0.55f)
                        a = Mathf.Max(a, Mathf.Clamp01((gap2 + 0.55f) * 0.65f));

                    // Glowing '<<' reverse chevron arrowheads at top (dy > 0.80) and bottom (dy < -0.80)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float cy = side * 0.88f;
                        float ly = dy - cy;
                        for (int k = 0; k < 2; k++)
                        {
                            float cx = -0.04f + k * 0.065f;
                            float lx = (dx - cx) * side; // Counter-clockwise arrow direction!
                            float distChev = Mathf.Abs(Mathf.Abs(ly) - (lx + 0.035f) * 0.85f);
                            if (lx > -0.035f && lx < 0.035f && Mathf.Abs(ly) < 0.048f && distChev < 0.014f)
                                a = 1f;
                        }
                    }

                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateGearOverlayTexture(int sz)
        {
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;

            for (int y = 0; y < sz; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float tooth = Mathf.Sin(ang * 14f) > 0.1f ? 0.94f : 0.78f;
                    float a = 0f;
                    if (r < tooth && r > 0.60f) a = 0.9f;
                    else if (r < 0.24f && r > 0.10f) a = 0.85f;
                    else if (r >= 0.22f && r <= 0.62f && Mathf.Abs(Mathf.Sin(ang * 3f)) < 0.16f) a = 0.85f;

                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
