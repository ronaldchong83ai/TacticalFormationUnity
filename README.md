# Tactical Formation - Unity 3D Tactical Game

A hex-based tactical formation game built in Unity with C#. Players command units on a hex grid,
maneuvering and attacking enemy forces in turn-based combat.

## Project Structure

```
TacticalFormationUnity/
├── Assets/
│   └── Scripts/
│       ├── Core/
│       │   └── GameManager.cs          # Bootstraps game, spawns teams, starts turns
│       ├── Data/
│       │   ├── UnitData.cs             # Scriptable unit definitions (stats, class, ability)
│       │   └── UnitStats.cs            # Runtime unit state (HP, position, alive/dead)
│       ├── Grid/
│       │   ├── HexCoord.cs             # Axial coordinate system + hex tile class
│       │   └── HexGrid.cs              # Grid generation, BFS range queries, click detection
│       ├── Units/
│       │   ├── Unit.cs                 # Unit MonoBehaviour (select, take damage, move, die)
│       │   └── UnitMover.cs            # Movement logic, pathfinding, selection management
│       ├── Combat/
│       │   ├── AttackResolver.cs       # Damage calculation, counter-attacks, damage popups
│       │   └── CombatManager.cs        # Attack initiation, range validation, combat flow
│       ├── Turns/
│       │   └── TurnManager.cs          # Phase management, unit turn ordering, game over
│       ├── AI/
│       │   └── AIController.cs         # Simple enemy AI (move toward player, attack)
│       └── UI/
│           ├── UnitInfoPanel.cs        # HUD showing selected unit stats
│           ├── ActionMenu.cs           # Move / Attack / Ability / End Turn buttons
│           └── HexCursor.cs            # Mouse hover highlighting, range indicators
```

## Setup

1. Open Unity 2022+ and create a new 3D project
2. Copy all files from `Assets/Scripts/` into your project's `Assets/Scripts/` folder
3. Create the following prefabs and assign them:
   - **HexTile prefab**: Plane or hex mesh with `HexTile` component + `SpriteRenderer`
   - **Unit prefab**: 3D model/sprite with `Unit` component + `SpriteRenderer`
4. Create a scene with:
   - **Camera** (positioned above the board, angled down ~45°)
   - **Canvas** with UI elements (UnitInfoPanel, ActionMenu)
   - **GameManager** empty object with `GameManager` component
   - **HexGrid** empty object with `HexGrid` component
   - **TurnManager** empty object with `TurnManager` component
   - **CombatManager** empty object with `CombatManager` + `AttackResolver`
   - **UnitMover** empty object with `UnitMover` component
   - **AIController** empty object with `AIController` component
   - **HexCursor** empty object with `HexCursor` component

## How to Play

1. **Player Turn**: Select a unit by clicking it. Use the action menu:
   - **Move**: Click a highlighted tile within movement range
   - **Attack**: Click an enemy within attack range
   - **Ability**: Use the unit's special ability
   - **End Turn**: Finish this unit's turn
2. When all player units have acted, the enemy AI takes its turn automatically
3. Repeat until all enemy units are defeated (victory) or all player units are defeated (defeat)

## Combat System

- **Damage = max(1, Attack - Defense)** — minimum 1 damage always dealt
- **Counter-attack**: Defender retaliates with 50% attack power if still alive and in range
- **Range**: Each unit has configurable `attackRange` (1 = melee, 2+ = ranged)
- **Movement**: BFS pathfinding within `moveRange` steps

## Extending

- **New Units**: Add entries to `UnitData[]` in the GameManager inspector
- **Abilities**: Extend `UnitData.abilityName` and implement ability logic in `CombatManager`
- **AI**: Replace `AIController` with a more sophisticated strategy (minimax, MCTS, etc.)
- **Terrain**: Add impassable tiles by setting `HexTile.IsWalkable = false`
- **Visuals**: Replace sprites/materials with 3D models, animations, and VFX

## Unit Classes

| Class | Role | Attack | Defense | Move | Range | Ability |
|-------|------|--------|---------|------|-------|---------|
| Warrior | Frontline | High | Medium | 3 | 1 | Charge (bonus damage on first attack) |
| Knight | Tank | Medium | High | 3 | 1 | Guard (protect adjacent ally) |
| Archer | Ranged | Medium | Low | 3 | 2 | Volley (attack all in area) |
| Mage | Support | Low | Low | 3 | 2 | Heal (restore ally HP) |
| Shield Bearer | Tank | Low | Very High | 2 | 1 | Wall (block enemy movement) |
| Commander | Support | Medium | Medium | 3 | 2 | Rally (buff adjacent allies) |

## Multiplayer & Deployment to Ubuntu Server

The game includes multiplayer support via WebSockets utilizing a custom lightweight Python relay server.

### 1. File Uploads to the Server
Upload the following files to your Ubuntu server:
- **WebGL Build**: Copy the contents of `webgl-build/` (`index.html`, `Build/`, `TemplateData/`) to `/tmp/webgl/` on the server.
- **Backend Script**: Copy `Server/relay_server.py` to `/tmp/backend/`.
- **Deployment Script**: Copy `deploy.sh` to `/tmp/deploy.sh`.

### 2. Run the Deployment Script
SSH into your Ubuntu server and execute:
```bash
chmod +x /tmp/deploy.sh
sudo /tmp/deploy.sh
```
The script will install all dependencies (Nginx, Python3 virtual environment, Certbot), configure compression/routing in Nginx, install the WebSocket server daemon (`tactical-relay.service`), and set up Let's Encrypt SSL.

### 3. Deploy Static Files
Move your WebGL files to Nginx's web root:
```bash
sudo cp -r /tmp/webgl/* /var/www/tactical-formation/
sudo chown -R www-data:www-data /var/www/tactical-formation
sudo chmod -R 755 /var/www/tactical-formation
```

### 4. Admin Commands
- **Check Relay Server Status**: `sudo systemctl status tactical-relay`
- **Restart Relay Server**: `sudo systemctl restart tactical-relay`
- **View Relay Logs**: `sudo journalctl -u tactical-relay -f`
- **Nginx Configuration**: `/etc/nginx/sites-enabled/tactical-formation`

