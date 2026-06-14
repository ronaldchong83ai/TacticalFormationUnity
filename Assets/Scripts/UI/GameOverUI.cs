using UnityEngine;
using UnityEngine.UI;
using TacticalFormation.Core;

namespace TacticalFormation.UI
{
    /// <summary>
    /// Game over screen showing victory/defeat, stats, and replay options.
    /// </summary>
    public class GameOverUI : MonoBehaviour
    {
        private GameObject panel;
        private Text resultText;
        private Text statsText;
        private Text aiLevelText;

        public void Initialize(Transform parent)
        {
            BuildPanel(parent);
            panel.SetActive(false);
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
            if (phase == GamePhase.GameOver)
            {
                Show();
            }
            else
            {
                if (panel != null) panel.SetActive(false);
            }
        }

        private void BuildPanel(Transform parent)
        {
            panel = MainMenuUI.CreatePanel(parent, "GameOverPanel", Color.clear);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.05f, 0.1f, 0.9f);

            var content = new GameObject("Content");
            content.transform.SetParent(panel.transform, false);
            var contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.15f, 0.2f);
            contentRt.anchorMax = new Vector2(0.85f, 0.8f);
            contentRt.sizeDelta = Vector2.zero;
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 15;
            layout.childControlWidth = true; layout.childControlHeight = false;

            resultText = MainMenuUI.CreateLabel(content.transform, "VICTORY!", 40, new Color(1f, 0.85f, 0.3f), 60);
            MainMenuUI.CreateSpacer(content.transform, 10);
            statsText = MainMenuUI.CreateLabel(content.transform, "", 16, new Color(0.7f, 0.7f, 0.8f), 60);
            aiLevelText = MainMenuUI.CreateLabel(content.transform, "", 18, new Color(0.5f, 0.8f, 0.5f), 30);
            MainMenuUI.CreateSpacer(content.transform, 20);

            MainMenuUI.CreateMenuButton(content.transform, "⚔  Play Again", new Color(0.2f, 0.5f, 0.7f), OnPlayAgain);
            MainMenuUI.CreateMenuButton(content.transform, "🏠  Main Menu", new Color(0.5f, 0.3f, 0.3f), OnMainMenu);
        }

        public void Show()
        {
            if (panel == null) return;
            panel.SetActive(true);

            var gpm = GamePhaseManager.Instance;
            if (gpm == null) return;

            bool won = gpm.PlayerWon;
            resultText.text = won ? "🎉 VICTORY!" : "💀 DEFEAT";
            resultText.color = won ? new Color(1f, 0.85f, 0.3f) : new Color(0.9f, 0.3f, 0.3f);

            statsText.text = $"Turns played: {gpm.TotalTurns}";

            if (gpm.CurrentMode == GameMode.VsAI)
            {
                string levelChange = won ? " ▲" : " ▼";
                aiLevelText.text = $"AI Level: {gpm.AILevel}/10{levelChange}";
                aiLevelText.gameObject.SetActive(true);
            }
            else
            {
                aiLevelText.gameObject.SetActive(false);
            }
        }

        private void OnPlayAgain()
        {
            panel.SetActive(false);
            // Reload scene
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        private void OnMainMenu()
        {
            panel.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
    }
}
