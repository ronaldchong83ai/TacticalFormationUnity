using UnityEngine;

namespace TacticalFormation.Core
{
    public enum GamePhase
    {
        Menu,
        Placement,
        Battle,
        GameOver
    }

    public enum GameMode
    {
        None,
        VsAI,
        VsNetwork
    }

    /// <summary>
    /// Central game phase state machine. Controls what UI and systems are active.
    /// </summary>
    public class GamePhaseManager : MonoBehaviour
    {
        public static GamePhaseManager Instance { get; private set; }

        public GamePhase CurrentPhase { get; private set; } = GamePhase.Menu;
        public GameMode CurrentMode { get; private set; } = GameMode.None;
        public int AILevel { get; set; } = 1;
        /// <summary>Alias for AILevel — matches Godot V2 naming and ActionMenu references.</summary>
        public int AIDifficulty { get => AILevel; set => AILevel = value; }
        public bool IsPlayerOne { get; set; } = true;
        public bool PlayerWon { get; private set; }
        public int TotalTurns { get; set; }
        public int UnitsLost { get; set; }

        public System.Action<GamePhase> OnPhaseChanged;
        public System.Action<GameMode> OnModeChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            // Load AI level from PlayerPrefs
            AILevel = PlayerPrefs.GetInt("AILevel", 1);
        }

        public void SetGameMode(GameMode mode)
        {
            CurrentMode = mode;
            OnModeChanged?.Invoke(mode);
        }

        public void TransitionTo(GamePhase phase)
        {
            if (CurrentPhase == phase) return;
            Debug.Log($"[GamePhaseManager] Phase: {CurrentPhase} -> {phase}");
            CurrentPhase = phase;
            OnPhaseChanged?.Invoke(phase);
        }

        public void StartPlacement()
        {
            TotalTurns = 0;
            UnitsLost = 0;
            TacticalFormation.GameManager.Instance?.ResetGame();
            TransitionTo(GamePhase.Placement);
        }

        public void StartBattle()
        {
            TransitionTo(GamePhase.Battle);
        }

        public void EndGame(bool playerWon)
        {
            PlayerWon = playerWon;
            if (CurrentMode == GameMode.VsAI)
            {
                if (playerWon)
                {
                    AILevel = Mathf.Min(10, AILevel + 1);  // Cap at 10 per design
                }
                else
                {
                    AILevel = Mathf.Max(1, AILevel - 1);
                }
                PlayerPrefs.SetInt("AILevel", AILevel);
                PlayerPrefs.Save();
            }
            TransitionTo(GamePhase.GameOver);
        }

        public void ReturnToMenu()
        {
            TacticalFormation.GameManager.Instance?.ResetGame();
            TransitionTo(GamePhase.Menu);
        }
    }
}
