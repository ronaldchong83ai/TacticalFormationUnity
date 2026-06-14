using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;
using TacticalFormation;
using TacticalFormation.Grid;
using TacticalFormation.Units;
using TacticalFormation.Data;
using TacticalFormation.Turns;
using TacticalFormation.Combat;
using TacticalFormation.AI;
using TacticalFormation.UI;
using TacticalFormation.Core;
using TacticalFormation.VFX;
using TacticalFormation.Network;

public static class AutoSceneBuilder
{
    [MenuItem("Tools/Build Tactical Formation Scene")]
    public static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 1. Camera & Lighting
        var mainCam = new GameObject("Main Camera");
        var cam = mainCam.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 7f;
        cam.transform.position = new Vector3(5.5f, 10f, 0.5f);
        cam.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.12f, 0.18f);
        mainCam.tag = "MainCamera";
        mainCam.AddComponent<AudioListener>();

        // Camera Controller
        var camCtrl = mainCam.AddComponent<CameraController>();
        camCtrl.minZoom = 4f;
        camCtrl.maxZoom = 15f;

        // Lighting
        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        light.color = new Color(1f, 0.95f, 0.9f);
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        light.shadows = LightShadows.Soft;

        // Ambient fill light
        var fillLight = new GameObject("Fill Light");
        var fl = fillLight.AddComponent<Light>();
        fl.type = LightType.Directional;
        fl.intensity = 0.4f;
        fl.color = new Color(0.7f, 0.8f, 1f);
        fl.transform.rotation = Quaternion.Euler(30f, 150f, 0f);

        // 2. Prefabs
        GameObject hexTilePrefab = CreateHexTilePrefab();
        GameObject unitPrefab = CreateUnitPrefab();

        // 3. Grid & Containers
        var gridGo = new GameObject("HexGrid");
        var hexGrid = gridGo.AddComponent<HexGrid>();
        hexGrid.boardSize = 8;
        hexGrid.hexWidth = 1f;
        hexGrid.hexHeight = 1f;
        hexGrid.hexTilePrefab = hexTilePrefab;

        var tileContainer = new GameObject("TileContainer");
        tileContainer.transform.parent = gridGo.transform;
        hexGrid.tileContainer = tileContainer.transform;

        var unitContainer = new GameObject("UnitContainer");

        // 4. Core Managers
        var gpmGo = new GameObject("GamePhaseManager");
        gpmGo.AddComponent<GamePhaseManager>();

        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<GameManager>();
        gm.hexGrid = hexGrid;
        gm.unitPrefab = unitPrefab;
        gm.unitContainer = unitContainer.transform;

        var tmGo = new GameObject("TurnManager");
        tmGo.AddComponent<TurnManager>();

        var cmGo = new GameObject("CombatManager");
        cmGo.AddComponent<CombatManager>();
        cmGo.AddComponent<AttackResolver>();

        var umGo = new GameObject("UnitMover");
        umGo.AddComponent<UnitMover>();

        var aiGo = new GameObject("AIController");
        aiGo.AddComponent<AIController>();

        var cursorGo = new GameObject("HexCursor");
        cursorGo.AddComponent<HexCursor>();

        var vfxGo = new GameObject("ParticleManager");
        vfxGo.AddComponent<ParticleManager>();

        var netGo = new GameObject("NetworkManager");
        netGo.AddComponent<NetworkManager>();

        // 5. Canvas & UI
        var eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<StandaloneInputModule>();

        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f; // Blend between width and height match
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;

        canvasGo.AddComponent<GraphicRaycaster>();

        // UI Components (they build their own panels in Initialize)
        var mainMenuGo = new GameObject("MainMenuUI");
        mainMenuGo.transform.SetParent(canvasGo.transform, false);
        mainMenuGo.AddComponent<MainMenuUI>();

        var instructionsGo = new GameObject("InstructionsUI");
        instructionsGo.transform.SetParent(canvasGo.transform, false);
        instructionsGo.AddComponent<InstructionsUI>();

        var lobbyGo = new GameObject("NetworkLobbyUI");
        lobbyGo.transform.SetParent(canvasGo.transform, false);
        lobbyGo.AddComponent<NetworkLobbyUI>();

        var placementGo = new GameObject("PlacementUI");
        placementGo.transform.SetParent(canvasGo.transform, false);
        placementGo.AddComponent<PlacementUI>();

        var actionMenuGo = new GameObject("ActionMenu");
        actionMenuGo.transform.SetParent(canvasGo.transform, false);
        actionMenuGo.AddComponent<ActionMenu>();

        var unitInfoGo = new GameObject("UnitInfoPanel");
        unitInfoGo.transform.SetParent(canvasGo.transform, false);
        unitInfoGo.AddComponent<UnitInfoPanel>();

        var gameOverGo = new GameObject("GameOverUI");
        gameOverGo.transform.SetParent(canvasGo.transform, false);
        gameOverGo.AddComponent<GameOverUI>();

        // 6. Save scene
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        string scenePath = "Assets/Scenes/Main.unity";
        
        EnsureShadersAreIncluded();

        EditorSceneManager.SaveScene(scene, scenePath);

        // Add to BuildSettings
        var scenes = new EditorBuildSettingsScene[1];
        scenes[0] = new EditorBuildSettingsScene(scenePath, true);
        EditorBuildSettings.scenes = scenes;

        Debug.Log("✅ Tactical Formation Scene Generated & Saved with all systems.");
    }

    private static void EnsureShadersAreIncluded()
    {
        // WebGL strips shaders and classes if they aren't explicitly referenced in the scene.
        // Create a dummy hidden object to hold materials with shaders we need at runtime.
        var dummy = new GameObject("ShaderReferences_Hidden");
        dummy.SetActive(false);
        var renderer = dummy.AddComponent<MeshRenderer>();
        
        var mat1 = new Material(Shader.Find("Standard"));
        var mat2 = new Material(Shader.Find("Particles/Standard Unlit"));
        var mat3Shader = Shader.Find("TacticalFormation/AnimeToon");
        var mat3 = mat3Shader != null
            ? new Material(mat3Shader)
            : new Material(Shader.Find("Standard"));
        
        renderer.sharedMaterials = new Material[] { mat1, mat2, mat3 };
    }

    private static GameObject CreateHexTilePrefab()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "HexTilePrefab";
        go.transform.localScale = new Vector3(0.95f, 0.1f, 0.95f);

        // Set material
        var mr = go.GetComponent<MeshRenderer>();
        var mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(0.85f, 0.85f, 0.82f);
        mat.SetFloat("_Glossiness", 0.3f);
        mr.material = mat;

        go.AddComponent<HexTile>();

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/HexTilePrefab.prefab");
        GameObject.DestroyImmediate(go);
        return prefab;
    }

    private static GameObject CreateUnitPrefab()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "UnitPrefab";
        go.transform.localScale = new Vector3(0.5f, 1f, 0.5f);

        var mr = go.GetComponent<MeshRenderer>();
        var mat = new Material(Shader.Find("Standard"));
        mat.color = Color.blue;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", Color.blue * 0.2f);
        mr.material = mat;

        go.AddComponent<Unit>();

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/UnitPrefab.prefab");
        GameObject.DestroyImmediate(go);
        return prefab;
    }
}
