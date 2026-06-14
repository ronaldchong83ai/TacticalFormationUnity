using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TacticalFormation.Core;

namespace TacticalFormation.UI
{
    /// <summary>
    /// Premium animated main menu — dark deep-space aesthetic with gold title,
    /// particle constellation background, difficulty slider, and styled buttons.
    /// Matches Godot V2 MainMenu.gd visual fidelity.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        private GameObject menuPanel;
        private Text titleLabel;
        private Text subtitleLabel;
        private Text aiLevelLabel;
        private Slider difficultySlider;
        private ParticleSystem bgParticles;
        private Coroutine titlePulseCoroutine;

        private int currentDifficulty = 1;

        public void Initialize(Canvas canvas)
        {
            BuildMenuPanel(canvas.transform);
            StartCoroutine(TitlePulse());
        }

        private void Start()
        {
            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.OnPhaseChanged += HandlePhaseChanged;
        }

        private void OnDestroy()
        {
            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (menuPanel != null)
                menuPanel.SetActive(phase == GamePhase.Menu);
        }

        public void BuildMenuPanel(Transform parent)
        {
            currentDifficulty = PlayerPrefs.GetInt("AILevel", 1);

            // ── Full-screen panel ─────────────────────────────────────────────
            menuPanel = new GameObject("MenuPanel");
            menuPanel.transform.SetParent(parent, false);
            var rt = menuPanel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero; rt.anchoredPosition = Vector2.zero;

            // Deep space background gradient
            var bg = menuPanel.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.02f, 0.10f);

            // Load custom premium generated background texture
            var tex = Resources.Load<Texture2D>("Textures/menu_bg");
            if (tex != null)
            {
                bg.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                bg.color = Color.white;
            }

            // ── Particle constellation background ──────────────────────────────
            BuildParticleBackground();

            // ── Decorative top line ────────────────────────────────────────────
            BuildDecoLine(parent, new Vector2(0f, -0.04f), new Color(0.6f, 0.4f, 1.0f, 0.5f));

            // ── Main content container (centered) ─────────────────────────────
            var content = new GameObject("Content");
            content.transform.SetParent(menuPanel.transform, false);
            var contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.15f, 0.05f);
            contentRt.anchorMax = new Vector2(0.85f, 0.95f);
            contentRt.sizeDelta = Vector2.zero;
            contentRt.anchoredPosition = Vector2.zero;
            var vLayout = content.AddComponent<VerticalLayoutGroup>();
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.spacing = 16f;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = false;
            vLayout.childForceExpandWidth = true;
            vLayout.padding = new RectOffset(20, 20, 20, 20);

            // ── Title ─────────────────────────────────────────────────────────
            titleLabel = CreateLabel(content.transform, "TACTICAL\nFORMATION 2", 88,
                new Color(1.0f, 0.84f, 0.0f), 200f);
            var cinzel = Resources.Load<Font>("Fonts/Cinzel-Bold");
            if (cinzel != null) titleLabel.font = cinzel;
            titleLabel.fontStyle = FontStyle.Bold;
            titleLabel.lineSpacing = 0.95f;
            titleLabel.color = new Color(1.0f, 0.84f, 0.0f);

            // Add shadow/outline effect to title for premium look
            var shadow = titleLabel.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0.3f, 0.15f, 0.0f, 0.6f);
            shadow.effectDistance = new Vector2(3f, -3f);
            shadow.useGraphicAlpha = true;

            // ── Subtitle ──────────────────────────────────────────────────────
            subtitleLabel = CreateLabel(content.transform, "Command Your Army.  Conquer the Field.", 30,
                new Color(0.75f, 0.65f, 0.95f), 48f);
            subtitleLabel.fontStyle = FontStyle.Bold;

            CreateSpacer(content.transform, 10f);

            // ── AI Difficulty slider row ───────────────────────────────────────
            var diffRow = new GameObject("DiffRow");
            diffRow.transform.SetParent(content.transform, false);
            var diffRowRt = diffRow.AddComponent<RectTransform>();
            diffRowRt.sizeDelta = new Vector2(0, 48f);
            var diffHLayout = diffRow.AddComponent<HorizontalLayoutGroup>();
            diffHLayout.childAlignment = TextAnchor.MiddleCenter;
            diffHLayout.spacing = 14f;
            diffHLayout.childControlWidth = false;
            diffHLayout.childControlHeight = true;
            diffHLayout.padding = new RectOffset(0, 0, 4, 4);

            aiLevelLabel = CreateLabel(diffRow.transform, $"AI Difficulty:  Level {currentDifficulty}", 28,
                new Color(0.7f, 0.85f, 1.0f), 44f);
            aiLevelLabel.rectTransform.sizeDelta = new Vector2(280f, 44f);
            aiLevelLabel.fontStyle = FontStyle.Bold;

            difficultySlider = BuildSlider(diffRow.transform, 1f, 10f, currentDifficulty);
            difficultySlider.onValueChanged.AddListener(OnDifficultyChanged);

            CreateSpacer(content.transform, 10f);

            // ── Buttons ───────────────────────────────────────────────────────
            CreateMenuButton(content.transform, "⚔  Battle vs AI",
                new Color(0.18f, 0.38f, 0.72f), new Color(0.35f, 0.55f, 0.95f), OnVsAIClicked);
            CreateMenuButton(content.transform, "🌐  Play Online (Host/Join)",
                new Color(0.12f, 0.48f, 0.28f), new Color(0.25f, 0.72f, 0.45f), OnPlayOnlineClicked);
            CreateMenuButton(content.transform, "📖  How to Play",
                new Color(0.36f, 0.22f, 0.55f), new Color(0.55f, 0.35f, 0.82f), OnInstructionsClicked);

            // ── Version label (bottom of screen) ─────────────────────────────
            var ver = new GameObject("Version");
            ver.transform.SetParent(menuPanel.transform, false);
            var verRt = ver.AddComponent<RectTransform>();
            verRt.anchorMin = new Vector2(0, 0);
            verRt.anchorMax = new Vector2(1, 0);
            verRt.sizeDelta = new Vector2(0, 30f);
            verRt.anchoredPosition = new Vector2(0, 14f);
            var verTxt = ver.AddComponent<Text>();
            verTxt.text = "v2.0  |  Tactical Formation 2  |  Unity WebGL";
            verTxt.fontSize = 16;
            verTxt.color = new Color(0.45f, 0.35f, 0.65f, 0.7f);
            verTxt.alignment = TextAnchor.MiddleCenter;
            verTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ── Particle background ───────────────────────────────────────────────
        private void BuildParticleBackground()
        {
            var psGo = new GameObject("BgParticles");
            psGo.transform.SetParent(menuPanel.transform, false);
            psGo.transform.localPosition = Vector3.zero;

            // We use a 2D canvas-space particle, but since Unity UI doesn't support
            // ParticleSystem in canvas, we build it as a world-space overlay
            // Using a Canvas Renderer trick — or simply use animated UI circles
            // For WebGL compatibility, simulate particles with animated Image elements
            StartCoroutine(SpawnBgOrbs());
        }

        private IEnumerator SpawnBgOrbs()
        {
            yield return null; // wait one frame for UI layout
            if (menuPanel == null) yield break;

            for (int i = 0; i < 40; i++)
            {
                SpawnOrb();
                yield return new WaitForSeconds(0.12f);
            }
        }

        private void SpawnOrb()
        {
            if (menuPanel == null) return;
            var orb = new GameObject("Orb");
            orb.transform.SetParent(menuPanel.transform, false);
            var rt = orb.AddComponent<RectTransform>();
            float size = Random.Range(3f, 8f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchorMin = rt.anchorMax = new Vector2(Random.Range(0f, 1f), 0f);
            rt.anchoredPosition = new Vector2(0, -size);

            var img = orb.AddComponent<Image>();
            float alpha = Random.Range(0.15f, 0.45f);
            img.color = new Color(
                Random.Range(0.4f, 0.7f),
                Random.Range(0.3f, 0.6f),
                Random.Range(0.7f, 1.0f),
                alpha
            );
            // Make circle shape
            img.sprite = null;

            StartCoroutine(AnimateOrb(orb, rt, img, Random.Range(3f, 8f)));
        }

        private IEnumerator AnimateOrb(GameObject orb, RectTransform rt, Image img, float speed)
        {
            if (orb == null) yield break;
            float targetY = Screen.height * Random.Range(1.0f, 1.4f);
            float startY = -10f;
            Vector2 startPos = rt.anchoredPosition;
            float elapsed = 0;
            float duration = targetY / speed * 0.1f;

            while (orb != null && elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                if (rt != null)
                    rt.anchoredPosition = new Vector2(startPos.x, Mathf.Lerp(startY, targetY * 5f, t));
                if (img != null)
                {
                    Color c = img.color;
                    // Fade in then out
                    c.a = t < 0.3f ? t / 0.3f * 0.45f : (t > 0.7f ? (1f - t) / 0.3f * 0.45f : 0.45f);
                    img.color = c;
                }
                yield return null;
            }
            if (orb != null) Destroy(orb);
            // Spawn a new orb to maintain density
            if (menuPanel != null && menuPanel.activeSelf)
                SpawnOrb();
        }

        // ── Title pulse animation ─────────────────────────────────────────────
        private IEnumerator TitlePulse()
        {
            yield return new WaitForSeconds(0.3f);
            while (true)
            {
                if (titleLabel == null) yield break;
                float t = 0;
                while (t < 1.5f) { t += Time.deltaTime; titleLabel.color = Color.Lerp(new Color(1.0f, 0.84f, 0.0f), new Color(1.1f, 0.95f, 0.5f), t / 1.5f); yield return null; }
                while (t > 0) { t -= Time.deltaTime; titleLabel.color = Color.Lerp(new Color(1.0f, 0.84f, 0.0f), new Color(1.1f, 0.95f, 0.5f), t / 1.5f); yield return null; }
            }
        }

        // ── Button callbacks ──────────────────────────────────────────────────
        private void OnVsAIClicked()
        {
            PlayerPrefs.SetInt("AILevel", currentDifficulty);
            PlayerPrefs.SetInt("GameMode", 0); // VsAI
            if (GamePhaseManager.Instance != null)
            {
                GamePhaseManager.Instance.AIDifficulty = currentDifficulty;
                GamePhaseManager.Instance.SetGameMode(GameMode.VsAI);
                GamePhaseManager.Instance.StartPlacement();
            }
        }

        private void OnPlayOnlineClicked()
        {
            var lobby = FindAnyObjectByType<NetworkLobbyUI>();
            if (lobby != null) lobby.Show();
            if (menuPanel != null) menuPanel.SetActive(false);
        }

        private void OnInstructionsClicked()
        {
            var instr = FindAnyObjectByType<InstructionsUI>();
            if (instr != null) instr.Show();
            if (menuPanel != null) menuPanel.SetActive(false);
        }

        private void OnDifficultyChanged(float value)
        {
            currentDifficulty = Mathf.RoundToInt(value);
            if (aiLevelLabel != null)
                aiLevelLabel.text = $"AI Difficulty:  Level {currentDifficulty}";
        }

        // ── Show / Hide ───────────────────────────────────────────────────────
        public void Show()
        {
            if (menuPanel != null) menuPanel.SetActive(true);
        }

        public void Hide()
        {
            if (menuPanel != null) menuPanel.SetActive(false);
        }

        // ── Decorative line ───────────────────────────────────────────────────
        private void BuildDecoLine(Transform parent, Vector2 anchorY, Color color)
        {
            var line = new GameObject("DecoLine");
            line.transform.SetParent(menuPanel.transform, false);
            var rt = line.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0.44f);
            rt.anchorMax = new Vector2(1, 0.44f);
            rt.sizeDelta = new Vector2(0, 1f);
            rt.anchoredPosition = Vector2.zero;
            var img = line.AddComponent<Image>();
            img.color = color;
        }

        // ── Slider builder ────────────────────────────────────────────────────
        private Slider BuildSlider(Transform parent, float min, float max, float value)
        {
            var sliderGo = new GameObject("DifficultySlider");
            sliderGo.transform.SetParent(parent, false);
            var rt = sliderGo.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180f, 38f);

            // Background
            var bg = new GameObject("Background");
            bg.transform.SetParent(sliderGo.transform, false);
            var bgRt = bg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0, 0.25f); bgRt.anchorMax = new Vector2(1, 0.75f);
            bgRt.sizeDelta = Vector2.zero;
            var bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0.1f, 0.1f, 0.22f);

            // Fill area
            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0, 0.25f); faRt.anchorMax = new Vector2(1, 0.75f);
            faRt.offsetMin = new Vector2(5, 0); faRt.offsetMax = new Vector2(-5, 0);
            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fillRt = fill.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one; fillRt.sizeDelta = Vector2.zero;
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.4f, 0.7f, 1.0f);

            // Handle area
            var handleArea = new GameObject("HandleSlideArea");
            handleArea.transform.SetParent(sliderGo.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero; haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(10, 0); haRt.offsetMax = new Vector2(-10, 0);
            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(22, 22);
            var hImg = handle.AddComponent<Image>();
            hImg.color = new Color(0.9f, 0.84f, 0f);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.value = value;

            var le = sliderGo.AddComponent<LayoutElement>();
            le.minWidth = 180f;

            return slider;
        }

        // ── Static UI Helpers (used by all UI classes) ────────────────────────

        public static GameObject CreatePanel(Transform parent, string name, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            return go;
        }

        public static Text CreateLabel(Transform parent, string text, int fontSize, Color color, float height = 30f)
        {
            var go = new GameObject("Label_" + text.Substring(0, Mathf.Min(8, text.Length)));
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0, height);
            var txt = go.AddComponent<Text>();
            txt.text = text;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.resizeTextForBestFit = false;
            return txt;
        }

        public static Button CreateMenuButton(Transform parent, string label, Color normalColor, Color hoverColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label.Replace(" ", "_") + "_Btn");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0, 72f);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 72f; le.preferredHeight = 72f;

            // Background with rounded feel via color
            var img = go.AddComponent<Image>();
            img.color = normalColor;

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = hoverColor;
            colors.pressedColor = hoverColor * 0.7f;
            colors.selectedColor = hoverColor;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            // Left accent bar
            var accent = new GameObject("AccentBar");
            accent.transform.SetParent(go.transform, false);
            var acRt = accent.AddComponent<RectTransform>();
            acRt.anchorMin = Vector2.zero; acRt.anchorMax = new Vector2(0, 1);
            acRt.sizeDelta = new Vector2(5, 0);
            acRt.anchoredPosition = Vector2.zero;
            var acImg = accent.AddComponent<Image>();
            acImg.color = hoverColor;

            // Text
            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero; txtRt.anchoredPosition = Vector2.zero;
            var txt = txtGo.AddComponent<Text>();
            txt.text = label;
            txt.fontSize = 30;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontStyle = FontStyle.Bold;

            return btn;
        }

        // Overload without hover color (derives from normal)
        public static Button CreateMenuButton(Transform parent, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            return CreateMenuButton(parent, label, bgColor, bgColor * 1.35f, onClick);
        }

        public static void CreateSpacer(Transform parent, float height)
        {
            var go = new GameObject("Spacer");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0, height);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
        }
    }
}
