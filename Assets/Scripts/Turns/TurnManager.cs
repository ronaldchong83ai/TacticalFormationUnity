using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Units;
using TacticalFormation.Grid;
using TacticalFormation.Core;
using TacticalFormation.Data;
using TacticalFormation.Network;

namespace TacticalFormation.Turns
{
    /// <summary>
    /// Manages turn-based flow: 1 unit activation per player turn (chess-like).
    /// State machine: IDLE -> UNIT_SELECTED -> MOVE_SELECTED -> ACTION_TARGETING -> ANIMATING
    /// </summary>
    public class TurnManager : MonoBehaviour
    {
        public static TurnManager Instance { get; private set; }

        public enum Phase { PlayerTurn, EnemyTurn, GameOver }
        public Phase CurrentPhase { get; private set; } = Phase.PlayerTurn;

        public enum TurnState { Idle, UnitSelected, MoveSelected, ActionTargeting, Animating }
        public TurnState CurrentTurnState { get; private set; } = TurnState.Idle;

        public int TurnNumber { get; private set; } = 1;
        public bool AbilityModeActive { get; set; }

        private List<Unit> playerUnits = new List<Unit>();
        private List<Unit> enemyUnits = new List<Unit>();

        public Unit SelectedUnit { get; private set; }
        private HexTile originalTile; // For undoing movement

        public System.Action<Phase> OnPhaseChanged;
        public System.Action<int> OnTurnChanged;
        public System.Action<Unit> OnUnitSelected;
        public System.Action<Unit> OnUnitDeselected;
        public System.Action OnTurnEnded;
        public System.Action<TurnState> OnTurnStateChanged;

        public List<Unit> PlayerUnits => playerUnits;
        public List<Unit> EnemyUnits => enemyUnits;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnUnitMoved += HandleNetworkUnitMoved;
                NetworkManager.Instance.OnUnitAttacked += HandleNetworkUnitAttacked;
                NetworkManager.Instance.OnOpponentTurnEnded += HandleNetworkOpponentTurnEnded;
            }
        }

        private void OnDestroy()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnUnitMoved -= HandleNetworkUnitMoved;
                NetworkManager.Instance.OnUnitAttacked -= HandleNetworkUnitAttacked;
                NetworkManager.Instance.OnOpponentTurnEnded -= HandleNetworkOpponentTurnEnded;
            }
        }

        private void HandleNetworkOpponentTurnEnded()
        {
            if (GamePhaseManager.Instance?.CurrentMode != GameMode.VsNetwork) return;
            Debug.Log("[TurnManager] Received OnOpponentTurnEnded from network");
            EndNetworkOpponentTurn();
        }

        private void HandleNetworkUnitMoved(Network.UnitMovedMsg msg)
        {
            if (GamePhaseManager.Instance?.CurrentMode != GameMode.VsNetwork) return;
            Debug.Log($"[TurnManager] Received OnUnitMoved: unit={msg.unitId}, from=({msg.fromQ},{msg.fromR}), to=({msg.toQ},{msg.toR})");

            // Note: the relay server already does NOT echo messages back to the sender,
            // so every unit_moved we receive here is genuinely from the opponent.
            int mirrorFromQ = HexGrid.Instance.boardSize - 1 - msg.fromQ;
            int mirrorFromR = HexGrid.Instance.boardSize - 1 - msg.fromR;
            int mirrorToQ = HexGrid.Instance.boardSize - 1 - msg.toQ;
            int mirrorToR = HexGrid.Instance.boardSize - 1 - msg.toR;

            var fromCoord = new HexCoord(mirrorFromQ, mirrorFromR);
            var toCoord = new HexCoord(mirrorToQ, mirrorToR);

            HexTile fromTile = HexGrid.Instance.GetTile(fromCoord);
            HexTile toTile = HexGrid.Instance.GetTile(toCoord);

            if (fromTile == null || toTile == null)
            {
                Debug.LogError($"[TurnManager] Invalid move tiles from network: from={fromCoord}, to={toCoord}");
                return;
            }

            Unit movingUnit = fromTile.CurrentUnit;
            if (movingUnit == null)
            {
                // Fallback: search by mapped ID
                string mappedId = msg.unitId;
                if (mappedId.StartsWith("P_")) mappedId = "E_" + mappedId.Substring(2);
                else if (mappedId.StartsWith("E_")) mappedId = "P_" + mappedId.Substring(2);

                CollectUnits();
                movingUnit = enemyUnits.Find(u => u.unitId == mappedId);
                if (movingUnit == null) movingUnit = playerUnits.Find(u => u.unitId == mappedId);
            }

            // Safety: if we somehow received a move for our own unit, ignore it
            if (movingUnit != null && movingUnit.isPlayerUnit)
            {
                Debug.LogWarning($"[TurnManager] Received network move for own unit {movingUnit.unitId} - ignoring");
                return;
            }

            if (movingUnit != null)
            {
                Debug.Log($"[TurnManager] Moving unit {movingUnit.name} from {movingUnit.CurrentTile.coord} to {toCoord}");
                SetTurnState(TurnState.Animating);
                movingUnit.MoveTo(toTile);
                StartCoroutine(WaitAfterNetworkMove());
            }
            else
            {
                Debug.LogError($"[TurnManager] Could not find moving unit for ID: {msg.unitId}");
            }
        }

        private IEnumerator WaitAfterNetworkMove()
        {
            yield return new WaitForSeconds(0.5f);
            SetTurnState(CurrentPhase == Phase.PlayerTurn ? TurnState.Idle : TurnState.Animating);
        }

        private void HandleNetworkUnitAttacked(Network.UnitAttackedMsg msg)
        {
            if (GamePhaseManager.Instance?.CurrentMode != GameMode.VsNetwork) return;
            Debug.Log($"[TurnManager] Received OnUnitAttacked: attacker={msg.attackerId}, defender={msg.defenderId}, useAbility={msg.useAbility}");

            string mappedAttackerId = msg.attackerId;
            if (mappedAttackerId.StartsWith("P_")) mappedAttackerId = "E_" + mappedAttackerId.Substring(2);
            else if (mappedAttackerId.StartsWith("E_")) mappedAttackerId = "P_" + mappedAttackerId.Substring(2);

            string mappedDefenderId = msg.defenderId;
            if (mappedDefenderId.StartsWith("P_")) mappedDefenderId = "E_" + mappedDefenderId.Substring(2);
            else if (mappedDefenderId.StartsWith("E_")) mappedDefenderId = "P_" + mappedDefenderId.Substring(2);

            CollectUnits();
            Unit attacker = enemyUnits.Find(u => u.unitId == mappedAttackerId);
            if (attacker == null) attacker = playerUnits.Find(u => u.unitId == mappedAttackerId);

            Unit defender = enemyUnits.Find(u => u.unitId == mappedDefenderId);
            if (defender == null) defender = playerUnits.Find(u => u.unitId == mappedDefenderId);

            if (attacker == null || defender == null)
            {
                Debug.LogError($"[TurnManager] Could not resolve network attacker ({mappedAttackerId}) or defender ({mappedDefenderId})");
                return;
            }

            SetTurnState(TurnState.Animating);
            Combat.CombatManager.activeNetworkResults = msg.targets;
            if (msg.useAbility)
            {
                Combat.CombatManager.Instance.ExecuteAbility(attacker, defender.CurrentTile, (success) =>
                {
                    Combat.CombatManager.activeNetworkResults = null;
                    CheckGameOver();
                    SetTurnState(CurrentPhase == Phase.PlayerTurn ? TurnState.Idle : TurnState.Animating);
                });
            }
            else
            {
                Combat.CombatManager.Instance.InitiateAttack(attacker, defender, (success) =>
                {
                    Combat.CombatManager.activeNetworkResults = null;
                    CheckGameOver();
                    SetTurnState(CurrentPhase == Phase.PlayerTurn ? TurnState.Idle : TurnState.Animating);
                });
            }
        }

        public void StartTurn()
        {
            TurnNumber = 1;
            if (GamePhaseManager.Instance != null && GamePhaseManager.Instance.CurrentMode == GameMode.VsNetwork)
            {
                CurrentPhase = GamePhaseManager.Instance.IsPlayerOne ? Phase.PlayerTurn : Phase.EnemyTurn;
                if (!GamePhaseManager.Instance.IsPlayerOne)
                {
                    SetTurnState(TurnState.Animating); // Blocks player input
                }
                else
                {
                    SetTurnState(TurnState.Idle);
                }
            }
            else
            {
                CurrentPhase = Phase.PlayerTurn;
                SetTurnState(TurnState.Idle);
            }
            CollectUnits();
            OnTurnChanged?.Invoke(TurnNumber);
            OnPhaseChanged?.Invoke(CurrentPhase);
            ResetUnitActions();
            ApplyHazards(playerUnits);
        }

        private void ApplyHazards(List<Unit> team)
        {
            foreach (var u in team)
            {
                if (!u.IsAlive) continue;
                // Lava Damage
                if (u.CurrentTile != null && u.CurrentTile.Hazard == TileHazard.Lava)
                {
                    u.TakeRawDamage(10);
                    if (VFX.ParticleManager.Instance != null)
                        VFX.ParticleManager.Instance.PlayHitEffect(u.transform.position);
                }
            }
        }

        private void SetTurnState(TurnState state)
        {
            CurrentTurnState = state;
            OnTurnStateChanged?.Invoke(state);
        }

        public void EndPlayerTurn()
        {
            if (CurrentPhase != Phase.PlayerTurn) return;
            CancelInvoke(nameof(EndPlayerTurn));

            // Mark selected unit as acted before deselect so the undo-move guard is skipped
            // This ensures that moving then ending turn KEEPS the unit at its new position.
            if (SelectedUnit != null && SelectedUnit.HasMoved && !SelectedUnit.HasActed)
                SelectedUnit.HasActed = true;

            DeselectUnit();
            AbilityModeActive = false;

            // Tick buffs for player units at end of player turn
            foreach (var u in playerUnits)
            {
                if (u.IsAlive) u.TickCooldowns();
            }

            CurrentPhase = Phase.EnemyTurn;
            OnPhaseChanged?.Invoke(CurrentPhase);

            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.TotalTurns++;

            ApplyHazards(enemyUnits);

            // Check if it's VS AI
            if (GamePhaseManager.Instance != null && GamePhaseManager.Instance.CurrentMode == GameMode.VsAI)
            {
                ResetUnitActions();
                StartCoroutine(ProcessAITurn());
            }
            else if (GamePhaseManager.Instance != null && GamePhaseManager.Instance.CurrentMode == GameMode.VsNetwork)
            {
                // Network: wait for opponent's turn via NetworkManager
                Debug.Log($"[TurnManager] Sending end_turn message for turn {TurnNumber}");
                NetworkManager.Instance?.SendTurnEnded(TurnNumber);
                OnTurnEnded?.Invoke();
            }
        }

        private void EndEnemyTurn()
        {
            if (CurrentPhase != Phase.EnemyTurn) return;

            // Tick buffs for enemy units
            foreach (var u in enemyUnits)
            {
                if (u.IsAlive) u.TickCooldowns();
            }

            TurnNumber++;
            CurrentPhase = Phase.PlayerTurn;
            SetTurnState(TurnState.Idle);
            OnTurnChanged?.Invoke(TurnNumber);
            OnPhaseChanged?.Invoke(CurrentPhase);
            ResetUnitActions();
            ApplyHazards(playerUnits);
            OnTurnEnded?.Invoke();
        }

        /// <summary>For network play: start the opponent's turn locally.</summary>
        public void StartNetworkOpponentTurn()
        {
            CurrentPhase = Phase.EnemyTurn;
            SetTurnState(TurnState.Animating);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        /// <summary>For network play: end the opponent's turn.</summary>
        public void EndNetworkOpponentTurn()
        {
            EndEnemyTurn();
        }

        private void ResetUnitActions()
        {
            CollectUnits();
            var activeTeam = CurrentPhase == Phase.PlayerTurn ? playerUnits : enemyUnits;
            foreach (var u in activeTeam)
            {
                u.HasActed = false;
                u.HasMoved = false;
            }
        }

        public bool SelectUnit(Unit unit)
        {
            if (CurrentPhase != Phase.PlayerTurn) return false;
            if (CurrentTurnState != TurnState.Idle) return false;
            if (!unit.isPlayerUnit || !unit.IsAlive || unit.HasActed) return false;

            SelectedUnit = unit;
            originalTile = unit.CurrentTile;
            SetTurnState(TurnState.UnitSelected);
            UnitMover.Instance.SelectedUnit = unit;
            AbilityModeActive = false;

            // Show move range
            var moveRange = HexGrid.Instance.GetTilesInRange(unit.CurrentTile, unit.stats.GetEffectiveMoveRange(unit.CurrentTile));
            HexGrid.Instance.ClearHighlights();
            HexGrid.Instance.HighlightMoveRange(moveRange);

            // Show attack range
            List<HexTile> attackRange;
            if (unit.stats.unitClass == UnitClass.Warrior || unit.stats.unitClass == UnitClass.Knight || unit.stats.unitClass == UnitClass.Assassin)
            {
                // Warrior, Knight, and Assassin can attack diagonally - use Chebyshev distance
                attackRange = HexGrid.Instance.GetTilesInChebyshevRadius(unit.CurrentTile, unit.stats.attackRange);
            }
            else
            {
                attackRange = HexGrid.Instance.GetTilesInRadius(unit.CurrentTile, unit.stats.attackRange);
            }
            HexGrid.Instance.HighlightAttackRange(attackRange, unit);

            OnUnitSelected?.Invoke(unit);
            return true;
        }

        public void DeselectUnit()
        {
            if (SelectedUnit != null)
            {
                // Undo move if not yet acted
                if (SelectedUnit.IsAlive && SelectedUnit.HasMoved && !SelectedUnit.HasActed && originalTile != null)
                {
                    if (GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork)
                    {
                        Network.NetworkManager.Instance?.SendUnitMoved(
                            SelectedUnit.unitId,
                            SelectedUnit.CurrentTile.coord.q,
                            SelectedUnit.CurrentTile.coord.r,
                            originalTile.coord.q,
                            originalTile.coord.r
                        );
                    }
                    SelectedUnit.TeleportTo(originalTile);
                    SelectedUnit.HasMoved = false;
                }

                var deselected = SelectedUnit;
                SelectedUnit = null;
                originalTile = null;
                SetTurnState(TurnState.Idle);
                UnitMover.Instance.ClearSelection();
                HexGrid.Instance.ClearHighlights();
                AbilityModeActive = false;
                OnUnitDeselected?.Invoke(deselected);
            }
        }

        public void UndoMove()
        {
            if (SelectedUnit != null && SelectedUnit.IsAlive && SelectedUnit.HasMoved && !SelectedUnit.HasActed && originalTile != null)
            {
                if (GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork)
                {
                    Network.NetworkManager.Instance?.SendUnitMoved(
                        SelectedUnit.unitId,
                        SelectedUnit.CurrentTile.coord.q,
                        SelectedUnit.CurrentTile.coord.r,
                        originalTile.coord.q,
                        originalTile.coord.r
                    );
                }
                SelectedUnit.TeleportTo(originalTile);
                SelectedUnit.HasMoved = false;
                SetTurnState(TurnState.UnitSelected);

                // Re-show ranges
                HexGrid.Instance.ClearHighlights();
                var moveRange = HexGrid.Instance.GetTilesInRange(originalTile, SelectedUnit.stats.GetEffectiveMoveRange(originalTile));
                HexGrid.Instance.HighlightMoveRange(moveRange);
                List<HexTile> attackRange;
                if (SelectedUnit.stats.unitClass == UnitClass.Warrior || SelectedUnit.stats.unitClass == UnitClass.Knight || SelectedUnit.stats.unitClass == UnitClass.Assassin)
                {
                    attackRange = HexGrid.Instance.GetTilesInChebyshevRadius(originalTile, SelectedUnit.stats.attackRange);
                }
                else
                {
                    attackRange = HexGrid.Instance.GetTilesInRadius(originalTile, SelectedUnit.stats.attackRange);
                }
                HexGrid.Instance.HighlightAttackRange(attackRange, SelectedUnit);
            }
        }

        public bool TryMoveUnit(HexTile targetTile)
        {
            if (CurrentTurnState != TurnState.UnitSelected || SelectedUnit == null) return false;
            if (SelectedUnit.HasMoved) return false;
            if (!UnitMover.Instance.CanMoveTo(targetTile)) return false;

            int fromQ = SelectedUnit.CurrentTile.coord.q;
            int fromR = SelectedUnit.CurrentTile.coord.r;
            int toQ = targetTile.coord.q;
            int toR = targetTile.coord.r;
            string unitId = SelectedUnit.unitId;

            SetTurnState(TurnState.Animating);
            HexGrid.Instance.ClearHighlights();

            if (GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork)
            {
                Network.NetworkManager.Instance?.SendUnitMoved(unitId, fromQ, fromR, toQ, toR);
            }

            UnitMover.Instance.MoveTo(targetTile, () =>
            {
                SelectedUnit.HasMoved = true;
                SetTurnState(TurnState.MoveSelected);

                // Show attack range from new position
                List<HexTile> attackRange;
                if (SelectedUnit.stats.unitClass == UnitClass.Warrior || SelectedUnit.stats.unitClass == UnitClass.Knight || SelectedUnit.stats.unitClass == UnitClass.Assassin)
                {
                    attackRange = HexGrid.Instance.GetTilesInChebyshevRadius(SelectedUnit.CurrentTile, SelectedUnit.stats.attackRange);
                }
                else
                {
                    attackRange = HexGrid.Instance.GetTilesInRadius(SelectedUnit.CurrentTile, SelectedUnit.stats.attackRange);
                }
                HexGrid.Instance.HighlightAttackRange(attackRange, SelectedUnit);
            });

            return true;
        }

        public bool TryAttackUnit(Unit defender)
        {
            if (SelectedUnit == null || !SelectedUnit.IsAlive || !defender.IsAlive) return false;
            if (CurrentTurnState != TurnState.UnitSelected && CurrentTurnState != TurnState.MoveSelected) return false;
            if (defender.isPlayerUnit == SelectedUnit.isPlayerUnit)
            {
                if (!AbilityModeActive || SelectedUnit.stats.unitClass != UnitClass.Healer)
                    return false;
            }

            if (AbilityModeActive && SelectedUnit.stats.unitClass == UnitClass.Healer)
            {
                if (defender.isPlayerUnit != SelectedUnit.isPlayerUnit)
                    return false;
            }

            if (AbilityModeActive && SelectedUnit.stats.unitClass == UnitClass.Assassin)
            {
                if (!Combat.CombatManager.IsBehind(SelectedUnit, defender))
                    return false;
            }

            if (AbilityModeActive && SelectedUnit.stats.unitClass == UnitClass.Knight)
            {
                int dq = defender.CurrentTile.coord.q - SelectedUnit.CurrentTile.coord.q;
                int dr = defender.CurrentTile.coord.r - SelectedUnit.CurrentTile.coord.r;
                if (dq != 0 && dr != 0 && Mathf.Abs(dq) != Mathf.Abs(dr))
                    return false;

                // Check line of sight (no blocking units between unit and target)
                int stepQ = dq == 0 ? 0 : (int)Mathf.Sign(dq);
                int stepR = dr == 0 ? 0 : (int)Mathf.Sign(dr);
                int curQ = SelectedUnit.CurrentTile.coord.q + stepQ;
                int curR = SelectedUnit.CurrentTile.coord.r + stepR;
                while (curQ != defender.CurrentTile.coord.q || curR != defender.CurrentTile.coord.r)
                {
                    var midTile = HexGrid.Instance.GetTile(new HexCoord(curQ, curR));
                    if (midTile != null && midTile.CurrentUnit != null)
                        return false;
                    curQ += stepQ;
                    curR += stepR;
                }
            }

            int dist = HexCoord.Distance(SelectedUnit.CurrentTile.coord, defender.CurrentTile.coord);

            // Warrior, Knight, and Assassin can attack diagonally - use Chebyshev distance
            bool usesChebyshev = SelectedUnit.stats.unitClass == UnitClass.Warrior || SelectedUnit.stats.unitClass == UnitClass.Knight || SelectedUnit.stats.unitClass == UnitClass.Assassin;
            int effectiveDist = usesChebyshev
                ? Mathf.Max(Mathf.Abs(SelectedUnit.CurrentTile.coord.q - defender.CurrentTile.coord.q),
                            Mathf.Abs(SelectedUnit.CurrentTile.coord.r - defender.CurrentTile.coord.r))
                : dist;

            if (AbilityModeActive)
            {
                // Use ability
                if (effectiveDist < 0 || effectiveDist > SelectedUnit.stats.abilityRange) return false;

                SetTurnState(TurnState.Animating);
                HexGrid.Instance.ClearHighlights();

                List<Network.TargetResult> targets = null;
                if (GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork)
                {
                    targets = Combat.CombatManager.Instance.PrecalculateCombatResult(SelectedUnit, defender, true);
                    Network.NetworkManager.Instance?.SendUnitAttacked(SelectedUnit.unitId, defender.unitId, true, targets);
                }
                Combat.CombatManager.activeNetworkResults = targets;

                Combat.CombatManager.Instance.ExecuteAbility(SelectedUnit, defender.CurrentTile, (success) =>
                {
                    if (success) CommitAction();
                });
                return true;
            }
            else
            {
                // Normal attack
                if (effectiveDist < 1 || effectiveDist > SelectedUnit.stats.attackRange) return false;

                SetTurnState(TurnState.Animating);
                HexGrid.Instance.ClearHighlights();

                List<Network.TargetResult> targets = null;
                if (GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork)
                {
                    targets = Combat.CombatManager.Instance.PrecalculateCombatResult(SelectedUnit, defender, false);
                    Network.NetworkManager.Instance?.SendUnitAttacked(SelectedUnit.unitId, defender.unitId, false, targets);
                }
                Combat.CombatManager.activeNetworkResults = targets;

                Combat.CombatManager.Instance.InitiateAttack(SelectedUnit, defender, (success) =>
                {
                    if (success) CommitAction();
                });
                return true;
            }
        }

        /// <summary>Use a self-targeting ability (Rally, Protect).</summary>
        public bool TryUseSelfAbility()
        {
            if (SelectedUnit == null || !SelectedUnit.IsAlive) return false;
            if (CurrentTurnState != TurnState.UnitSelected && CurrentTurnState != TurnState.MoveSelected) return false;

            if (SelectedUnit.stats.unitClass == UnitClass.Commander ||
                SelectedUnit.stats.unitClass == UnitClass.ShieldBearer)
            {
                SetTurnState(TurnState.Animating);
                HexGrid.Instance.ClearHighlights();

                if (GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork)
                {
                    Network.NetworkManager.Instance?.SendUnitAttacked(SelectedUnit.unitId, SelectedUnit.unitId, true, new List<Network.TargetResult>());
                }

                Combat.CombatManager.Instance.ExecuteAbility(SelectedUnit, SelectedUnit.CurrentTile, (success) =>
                {
                    if (success) CommitAction();
                });
                return true;
            }
            return false;
        }

        public void ToggleAbilityMode()
        {
            if (SelectedUnit == null) return;
            AbilityModeActive = !AbilityModeActive;

            HexGrid.Instance.ClearHighlights();

            if (AbilityModeActive)
            {
                // Commander (Rally) and ShieldBearer (Protect) are self-targeting — no tile selection needed.
                // They are triggered directly via TryUseSelfAbility(); skip highlighting.
                if (SelectedUnit.stats.unitClass == UnitClass.Commander ||
                    SelectedUnit.stats.unitClass == UnitClass.ShieldBearer)
                {
                    // No tile highlight for self-cast abilities
                }
                else if (SelectedUnit.stats.unitClass == UnitClass.Knight)
                {
                    // Knight Charge: only highlight tiles that have enemies in valid charge lines
                    var chargeTargets = GetKnightChargeTargets();
                    HexGrid.Instance.HighlightAbilityRange(chargeTargets);
                }
                else
                {
                    // Show only valid ability targets (enemies for offensive, allies for Healer, etc.)
                    var validTargets = Combat.CombatManager.Instance.GetValidAbilityTargets(SelectedUnit);
                    HexGrid.Instance.HighlightAbilityRange(validTargets);
                }
            }
            else
            {
                // Show attack range
                List<HexTile> attackRange;
                if (SelectedUnit.stats.unitClass == UnitClass.Warrior || SelectedUnit.stats.unitClass == UnitClass.Knight || SelectedUnit.stats.unitClass == UnitClass.Assassin)
                {
                    attackRange = HexGrid.Instance.GetTilesInChebyshevRadius(SelectedUnit.CurrentTile, SelectedUnit.stats.attackRange);
                }
                else
                {
                    attackRange = HexGrid.Instance.GetTilesInRadius(SelectedUnit.CurrentTile, SelectedUnit.stats.attackRange);
                }
                HexGrid.Instance.HighlightAttackRange(attackRange, SelectedUnit);

                if (!SelectedUnit.HasMoved)
                {
                    var moveRange = HexGrid.Instance.GetTilesInRange(SelectedUnit.CurrentTile, SelectedUnit.stats.GetEffectiveMoveRange(SelectedUnit.CurrentTile));
                    HexGrid.Instance.HighlightMoveRange(moveRange);
                }
            }
        }

        /// <summary>Get tiles with enemies that are reachable by Knight's charge (straight lines only).</summary>
        private List<HexTile> GetKnightChargeTargets()
        {
            var result = new List<HexTile>();
            var origin = SelectedUnit.CurrentTile.coord;

            foreach (var tile in HexGrid.Instance.GetAllTiles())
            {
                if (tile.CurrentUnit == null || !tile.CurrentUnit.IsAlive) continue;
                if (tile.CurrentUnit.isPlayerUnit == SelectedUnit.isPlayerUnit) continue;

                int dq = tile.coord.q - origin.q;
                int dr = tile.coord.r - origin.r;
                int dist = Mathf.Max(Mathf.Abs(dq), Mathf.Abs(dr)); // Chebyshev distance

                // Valid charge line: same row, same column, or perfect diagonal
                bool isValidCharge = (dq == 0) || (dr == 0) || (Mathf.Abs(dq) == Mathf.Abs(dr));

                if (isValidCharge && dist >= 1 && dist <= SelectedUnit.stats.abilityRange)
                {
                    int stepQ = dq == 0 ? 0 : (int)Mathf.Sign(dq);
                    int stepR = dr == 0 ? 0 : (int)Mathf.Sign(dr);
                    int curQ = origin.q + stepQ;
                    int curR = origin.r + stepR;
                    bool obstructed = false;
                    while (curQ != tile.coord.q || curR != tile.coord.r)
                    {
                        var midTile = HexGrid.Instance.GetTile(new HexCoord(curQ, curR));
                        if (midTile != null && midTile.CurrentUnit != null)
                        {
                            obstructed = true;
                            break;
                        }
                        curQ += stepQ;
                        curR += stepR;
                    }
                    if (!obstructed)
                    {
                        result.Add(tile);
                    }
                }
            }
            return result;
        }

        private void CommitAction()
        {
            if (SelectedUnit != null)
            {
                SelectedUnit.HasActed = true;
            }

            CheckGameOver();

            if (CurrentPhase != Phase.GameOver)
            {
                var deselected = SelectedUnit;
                SelectedUnit = null;
                originalTile = null;
                AbilityModeActive = false;
                UnitMover.Instance.ClearSelection();
                HexGrid.Instance.ClearHighlights();

                SetTurnState(TurnState.Idle);
                Combat.CombatManager.activeNetworkResults = null;
                OnUnitDeselected?.Invoke(deselected);

                // Auto end turn after action
                Invoke(nameof(EndPlayerTurn), 0.5f);
            }
        }

        private IEnumerator ProcessAITurn()
        {
            SetTurnState(TurnState.Animating);
            yield return new WaitForSeconds(0.5f);

            var ai = FindAnyObjectByType<AI.AIController>();
            if (ai != null && enemyUnits.Exists(u => u.IsAlive))
            {
                yield return ai.ExecuteMinimaxTurn(enemyUnits, playerUnits);
            }

            CheckGameOver();

            if (CurrentPhase != Phase.GameOver)
            {
                EndEnemyTurn();
            }
        }

        public void CollectUnits()
        {
            playerUnits.Clear();
            enemyUnits.Clear();

            foreach (var unit in FindObjectsByType<Unit>(FindObjectsInactive.Exclude))
            {
                if (!unit.IsAlive) continue;
                if (unit.isPlayerUnit) playerUnits.Add(unit);
                else enemyUnits.Add(unit);
            }
        }

        public void CheckGameOver()
        {
            CollectUnits();
            bool playerCmdrAlive = playerUnits.Exists(u => u.stats.unitClass == UnitClass.Commander && u.IsAlive);
            bool enemyCmdrAlive = enemyUnits.Exists(u => u.stats.unitClass == UnitClass.Commander && u.IsAlive);

            if (!playerCmdrAlive || !enemyCmdrAlive)
            {
                CurrentPhase = Phase.GameOver;
                OnPhaseChanged?.Invoke(Phase.GameOver);

                bool playerWon = playerCmdrAlive;
                Debug.Log(playerWon ? "Victory!" : "Defeat!");

                if (GamePhaseManager.Instance != null)
                    GamePhaseManager.Instance.EndGame(playerWon);
            }
        }

        public void ResetTurnManager()
        {
            if (SelectedUnit != null)
            {
                var deselected = SelectedUnit;
                SelectedUnit = null;
                OnUnitDeselected?.Invoke(deselected);
            }
            originalTile = null;
            playerUnits.Clear();
            enemyUnits.Clear();
            CurrentPhase = Phase.PlayerTurn;
            TurnNumber = 1;
            AbilityModeActive = false;
            SetTurnState(TurnState.Idle);
            if (UnitMover.Instance != null)
            {
                UnitMover.Instance.ClearSelection();
            }
        }
    }
}
