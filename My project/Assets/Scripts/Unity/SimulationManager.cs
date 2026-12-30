using System;
using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using Terrain = RocketSim.Core.Terrain;

namespace RocketSim.Unity
{
    public sealed partial class SimulationManager : MonoBehaviour
    {
        [SerializeField] private float simulationSpeed = 1f;
        [SerializeField] private double maximumIntegrationStepSeconds = 600;
        [SerializeField] private double relativeTolerance = 1e-10;
        [SerializeField] private double positionToleranceMeters = 0.1;
        [SerializeField] private double velocityToleranceMetersPerSecond = 1e-6;
        [SerializeField] private double capsuleMassKg = 5000;
        [SerializeField] private RocketStageConfig[] stageConfigs;
        [SerializeField] private double rocketDryMassKg = 20000;
        [SerializeField] private double rocketInitialFuelKg = 300000;
        [SerializeField] private double rocketMaximumThrustNewtons = 5000000;
        [SerializeField] private double rocketSpecificImpulseSeconds = 380;
        private const double UnitsPerMeter = 1e-8;
        private const float StartZoom = 0.000005f, MinZoom = 0.000001f, MaxZoom = 3000f;
        private readonly float[] speeds = { 0, 1, 2, 3, 10, 60, 600, 3600, 21600 };
        private readonly string[] speedLabels = { "Pauze", "1x", "2x", "3x", "10x", "60x", "600x", "3600x", "21600x" };
        private int speedIndex = 1;
        private bool wasInSpace;
        private bool showMainMenu = true, flightStarted;
        private bool showCheats, cheatNoGravity, cheatNoDrag, cheatInfiniteFuel, cheatNoDamage;
        private GameDifficulty selectedDifficulty = GameDifficulty.Medium, activeDifficulty = GameDifficulty.Medium;
        private GravitySystem system;
        private RocketController rocket;
        private readonly List<Transform> detachedVisuals = new List<Transform>();
        private readonly List<DetachedStage> explodedStages = new List<DetachedStage>();
        private readonly List<ShapeMesh> detachedReentryVisuals = new List<ShapeMesh>();
        private readonly List<string> detachedNames = new List<string>();
        private readonly List<DoubleVector2> previousDetachedPositions = new List<DoubleVector2>();
        private readonly List<DoubleVector2> currentDetachedPositions = new List<DoubleVector2>();
        private readonly List<double> previousDetachedOrientations = new List<double>(), currentDetachedOrientations = new List<double>();
        private int selectedStage = -1;
        private int mapFollowStage = -1;
        private Transform rocketVisual, flame;
        private ParachuteView parachute;
        // The packed parachute is gone from its holder.
        private bool holderEmpty;
        private LegsView legs;
        private readonly List<Transform> wheels = new List<Transform>();
        private readonly List<List<Transform>> detachedWheels = new List<List<Transform>>();
        private ShapeMesh reentryFlame;
        private ShapeMesh exhaustFlames;
        // How hot every engine is, from 0 to 1, and the layer that shows it.
        private readonly Dictionary<PlacedPart, float> engineHeat = new Dictionary<PlacedPart, float>();
        private readonly List<EngineSprite> engineSprites = new List<EngineSprite>();
        private ParticleSystem smokeParticles, groundSmokeParticles, explosionFireParticles, explosionSmokeParticles, explosionDebrisParticles;
        private AudioSource musicAudio;
        private GameSounds sounds;
        private readonly ParticleSystem.Particle[] groundSmokeBuffer = new ParticleSystem.Particle[1800];
        private Vector3 groundSmokeNormal = Vector3.up;
        private readonly List<(Vector2 Place, Vector2 Back, float Scale, RocketDesign.EngineSpec Engine, float Ground)> nozzles = new List<(Vector2, Vector2, float, RocketDesign.EngineSpec, float)>();
        private double smokeParticleBudget, groundSmokeBudget;
        private double renderedParticleTime, lastParticleTime;
        private Texture2D rocketMarker;
        private readonly List<Vector2> plasmaLeftEdge = new List<Vector2>();
        private readonly List<Vector2> plasmaRightEdge = new List<Vector2>();
        private List<DoubleVector2> predictedPath = new List<DoubleVector2>();
        private readonly List<List<DoubleVector2>> detachedPredictedPaths = new List<List<DoubleVector2>>();
        private OrbitPrediction rocketPrediction;
        private readonly List<OrbitPrediction> stagePredictions = new List<OrbitPrediction>();
        private readonly Dictionary<int, bool> hiddenStagePaths = new Dictionary<int, bool>();
        private bool showRocketPath = true;
        private bool navigateToMoon;
        private LunarTransferPlan lunarPlan;
        private bool lunarPlanLocked;
        private double lunarBurnDeltaV;
        private IEnumerator<LunarTransferPlan> lunarTask;
        private readonly System.Diagnostics.Stopwatch lunarWatch = new System.Diagnostics.Stopwatch();
        private int lunarGeneration, lunarTaskGeneration;
        private double lunarTaskEpoch, lunarBurnStartTime, lunarTaskMass;
        private float nextLunarCompute;
        private string lunarError;
        private float nextPredictionTime;
        private double explosionStart = -1;
        private float reentryIntensity, explosionStrength;
        private bool followRocket = true;
        private SimulationClock clock;
        private Transform[] visuals;
        private DoubleVector2[] previousBodyPositions, currentBodyPositions;
        private double[] previousBodyRotations, currentBodyRotations;
        private DoubleVector2 previousRocketPosition, currentRocketPosition;
        private double previousRocketOrientation, currentRocketOrientation;
        private DoubleVector2 renderedEarthPosition, renderedRocketPosition;
        private float renderedEarthRotation;
        private Camera view;
        private Vector2 cameraOffset;
        private Vector2 renderOrigin;
        private double renderOriginX, renderOriginY;
        private readonly ParticleSystem.Particle[] shiftedParticleBuffer = new ParticleSystem.Particle[18000];
        private float cameraZoom = StartZoom;
        private bool showMap, mapVisited, mapFollowRocket;
        private Vector2 lastVelocityArrowDirection = new Vector2(0, -1);
        private float cameraRotationDegrees;
        private Vector2 savedCameraOffset, mapCameraOffset;
        private float savedCameraZoom, mapCameraZoom = .15f;
        private GroundView ground;
        private Transform sunGlow;
        private bool rocketWasInWater;
        private readonly List<DetachedStage> wetStages = new List<DetachedStage>();
        private Transform atmosphere;
        private Transform starField;
        private Transform launchTower;
        private float previousEarthRotation;
        // Recompiling during play clears the simulation, so stop playing.
        private void OnEnable()
        {
#if UNITY_EDITOR
            if (rocket != null) return;
            Debug.Log("De code is opnieuw gecompileerd. Druk opnieuw op Play.");
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
        private void Awake()
        {
            selectedDifficulty = (GameDifficulty)Mathf.Clamp(PlayerPrefs.GetInt("RocketDifficulty", (int)GameDifficulty.Medium), 0, 2);
            activeDifficulty = selectedDifficulty;
            LoadRocketDesign();
            activeDesign = savedDesign;
            ResetSimulationState();
            view = Camera.main != null ? Camera.main : CreateCamera();
            if (FindFirstObjectByType<AudioListener>() == null) view.gameObject.AddComponent<AudioListener>();
            sounds = new GameSounds(transform);
            musicAudio = gameObject.AddComponent<AudioSource>();
            musicAudio.playOnAwake = false; musicAudio.loop = true; musicAudio.spatialBlend = 0; musicAudio.volume = .2f;
            musicAudio.clip = Resources.Load<AudioClip>("GameMusic");
            if (musicAudio.clip != null) musicAudio.Play();
            view.orthographic = true;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.004f, .006f, .016f);
            starField = CreateStarField();
            cameraOffset = new Vector2(0, (float)(system.Bodies[1].RadiusMeters * UnitsPerMeter));
            var mesh = CreateCircleMesh();
            visuals = new Transform[3]; string[] pictures = { "PlanetSun", "PlanetEarth", "PlanetMoon" };
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject(system.Bodies[i].Name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                var material = new Material(shader);
                material.mainTexture = Resources.Load<Texture2D>(pictures[i]);
                renderer.material = material;
                visuals[i] = go.transform;
                float diameter = (float)(2 * system.Bodies[i].RadiusMeters * UnitsPerMeter);
                visuals[i].localScale = new Vector3(diameter, diameter, 1);
            }
            ground = new GroundView(UnitsPerMeter);
            sunGlow = CreateSunGlow();
            var atmosphereObject = new GameObject("Atmosfeer");
            atmosphereObject.AddComponent<MeshFilter>().sharedMesh = CreateAtmosphereMesh();
            var atmosphereRenderer = atmosphereObject.AddComponent<MeshRenderer>();
            atmosphereRenderer.material = new Material(Shader.Find("Sprites/Default"));
            atmosphere = atmosphereObject.transform;
            launchTower = LaunchTowerView.Create();
            launchTower.localScale = new Vector3((float)UnitsPerMeter, (float)UnitsPerMeter, 1);
            rocketVisual = CreateRocketVisual(rocket.Stages.Count, out flame);
            reentryFlame = new ShapeMesh("Verhitting in de atmosfeer");
            parachute = new ParachuteView();
            rocketMarker = CreateRocketMarker();
            exhaustFlames = new ShapeMesh("Motorvlammen");
            smokeParticles = CreateExhaustParticles(true);
            var exhaustSmokeMain = smokeParticles.main;
            exhaustSmokeMain.simulationSpace = ParticleSystemSimulationSpace.World;
            exhaustSmokeMain.startLifetime = new ParticleSystem.MinMaxCurve(120f, 240f);
            exhaustSmokeMain.maxParticles = 18000;
            var exhaustSmokeSize = smokeParticles.sizeOverLifetime;
            exhaustSmokeSize.enabled = true;
            exhaustSmokeSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1f, 1, 3f));
            // Long-lived particles must become visible in the first second, not
            // only after a large fraction of their several-minute lifetime.
            var smokeColors = smokeParticles.colorOverLifetime;
            var smokeGradient = new Gradient();
            smokeGradient.SetKeys(new[] { new GradientColorKey(new Color(1, .72f, .42f), 0), new GradientColorKey(new Color(.95f, .97f, 1), .006f),
                new GradientColorKey(new Color(.72f, .79f, .88f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.92f, .002f),
                    new GradientAlphaKey(.75f, .5f), new GradientAlphaKey(0, 1) });
            smokeColors.color = new ParticleSystem.MinMaxGradient(smokeGradient);
            groundSmokeParticles = CreateExhaustParticles(true);
            groundSmokeParticles.name = "Grondrook";
            var groundSmokeMain = groundSmokeParticles.main;
            groundSmokeMain.startLifetime = new ParticleSystem.MinMaxCurve(12f, 20f);
            groundSmokeMain.startSize = new ParticleSystem.MinMaxCurve(7f * (float)UnitsPerMeter, 15f * (float)UnitsPerMeter);
            var groundSmokeSize = groundSmokeParticles.sizeOverLifetime;
            groundSmokeSize.enabled = true;
            groundSmokeSize.size = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            explosionFireParticles = CreateExhaustParticles(false);
            explosionFireParticles.name = "Explosievuur";
            var fireMain = explosionFireParticles.main;
            fireMain.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.4f);
            fireMain.startSize = new ParticleSystem.MinMaxCurve(8f * (float)UnitsPerMeter, 20f * (float)UnitsPerMeter);
            explosionSmokeParticles = CreateExhaustParticles(true);
            explosionSmokeParticles.name = "Explosierook";
            var smokeMain = explosionSmokeParticles.main;
            smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(5f * (float)UnitsPerMeter, 12f * (float)UnitsPerMeter);
            var smokeSize = explosionSmokeParticles.sizeOverLifetime;
            smokeSize.enabled = true;
            smokeSize.size = new ParticleSystem.MinMaxCurve(1f, 2.2f);
            explosionDebrisParticles = CreateExhaustParticles(true);
            explosionDebrisParticles.name = "Explosiebrokstukken";
            var debrisMain = explosionDebrisParticles.main;
            debrisMain.startLifetime = new ParticleSystem.MinMaxCurve(2f, 5f);
            debrisMain.startSize = new ParticleSystem.MinMaxCurve(.8f * (float)UnitsPerMeter, 2.5f * (float)UnitsPerMeter);
            var debrisColors = explosionDebrisParticles.colorOverLifetime;
            var debrisGradient = new Gradient();
            debrisGradient.SetKeys(new[] { new GradientColorKey(new Color(.7f, .55f, .42f), 0), new GradientColorKey(new Color(.22f, .2f, .18f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .8f), new GradientAlphaKey(0, 1) });
            debrisColors.color = new ParticleSystem.MinMaxGradient(debrisGradient);
            var debrisTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var debrisPixels = new Color[16 * 16];
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                debrisPixels[y * 16 + x] = new Color(1, 1, 1, (x > 2 + y / 4 && x < 14 - y / 3 && y > 2 && y < 14) ? 1 : 0);
            debrisTexture.SetPixels(debrisPixels); debrisTexture.Apply();
            explosionDebrisParticles.GetComponent<ParticleSystemRenderer>().material.mainTexture = debrisTexture;
        }
        private void ResetSimulationState()
        {
            var difficulty = DifficultySettings.For(activeDifficulty);
            foreach (var visual in detachedVisuals) if (visual != null) Destroy(visual.gameObject);
            foreach (var visual in detachedReentryVisuals) visual.Destroy();
            detachedReentryVisuals.Clear(); detachedVisuals.Clear(); detachedWheels.Clear(); detachedNames.Clear(); explodedStages.Clear(); previousDetachedPositions.Clear(); currentDetachedPositions.Clear(); previousDetachedOrientations.Clear(); currentDetachedOrientations.Clear(); selectedStage = -1;
            system = GravitySystem.CreateSolarSystem(earthRotates: false);
            system.MaxStepSeconds = maximumIntegrationStepSeconds;
            system.RelativeTolerance = relativeTolerance;
            system.PositionToleranceMeters = positionToleranceMeters;
            system.VelocityToleranceMetersPerSecond = velocityToleranceMetersPerSecond;
            rocket = RocketController.OnEarthSurface(system, rocketDryMassKg, rocketInitialFuelKg, rocketMaximumThrustNewtons, rocketSpecificImpulseSeconds);
            var configuredStages = activeDesign.BuildStages(difficulty.FuelMultiplier);
            rocket.ConfigureStages(activeDesign.TopMass, configuredStages);
            rocket.ConfigureCapsuleSystems(activeDesign.HeatShield, activeDesign.Parachute);
            rocket.ConfigureTopLength(activeDesign.TopHeight);
            rocket.ConfigureTopParts(activeDesign.Top);
            chosenEngines.Clear(); burningEngines.Clear(); enginesStarted = false;
            ApplyCheats();
            rocket.SafeLandingSpeedMetersPerSecond = difficulty.SafeLandingSpeed;
            rocket.BurnUpHeatLoad = difficulty.HeatLimit;
            if (rocketVisual != null)
            {
                Destroy(rocketVisual.gameObject);
                rocketVisual = CreateRocketVisual(rocket.Stages.Count, out flame);
            }
            PlaceLoosePieces(difficulty.FuelMultiplier);
            clock = new SimulationClock(0.1, 1000);
            if (previousBodyPositions == null || previousBodyPositions.Length != system.Bodies.Count)
            {
                previousBodyPositions = new DoubleVector2[system.Bodies.Count];
                currentBodyPositions = new DoubleVector2[system.Bodies.Count];
                previousBodyRotations = new double[system.Bodies.Count];
                currentBodyRotations = new double[system.Bodies.Count];
            }
            CaptureCurrentSimulationState();
            StorePreviousSimulationState();
            renderedEarthPosition = InterpolateBodyPosition(1, 0);
            renderedRocketPosition = currentRocketPosition;
            renderedEarthRotation = InterpolateBodyRotation(1, 0);
            previousEarthRotation = renderedEarthRotation;
            simulationSpeed = speeds[1];
            speedIndex = 1; wasInSpace = false;
            followRocket = true;
            showMap = false; mapVisited = false; mapFollowRocket = false; mapFollowStage = -1; cameraRotationDegrees = 0; explosionStart = -1;
            navigateToMoon = false; lunarPlan = null; lunarPlanLocked = false; lunarBurnDeltaV = 0;
            lunarGeneration++; lunarTask = null; nextLunarCompute = 0; lunarError = null;
            lastVelocityArrowDirection = new Vector2(0, -1);
            savedCameraOffset = Vector2.zero;
            mapCameraOffset = Vector2.zero;
            savedCameraZoom = StartZoom;
            mapCameraZoom = .15f;
            reentryIntensity = 0;
            engineHeat.Clear();
            if (smokeParticles != null) smokeParticles.Clear();
            if (groundSmokeParticles != null) groundSmokeParticles.Clear();
            if (explosionFireParticles != null) explosionFireParticles.Clear();
            if (explosionDebrisParticles != null) explosionDebrisParticles.Clear();
            if (explosionSmokeParticles != null) explosionSmokeParticles.Clear();
            sounds?.StopAll();
            ground?.Clear(); wetStages.Clear(); rocketWasInWater = false;
            smokeParticleBudget = groundSmokeBudget = 0;
            renderedParticleTime = lastParticleTime = 0;
            renderOrigin = Vector2.zero;
            renderOriginX = renderOriginY = 0;
            cameraZoom = StartZoom;
            cameraOffset = new Vector2(0, (float)(system.Bodies[1].RadiusMeters * UnitsPerMeter));
        }
        private void Update()
        {
            if (rocket == null) return;
            ReadTouches();
            if (showBuilder) HandleBuilderTouches();
            if (!showMainMenu) HandleRocketInput();
            if (!showMainMenu && navigateToMoon && !lunarPlanLocked && lunarPlan != null && lunarPlan.NumericallyVerified &&
                clock.SimulationTimeSeconds > lunarBurnStartTime + 15)
            { lunarPlan = null; lunarGeneration++; lunarTask = null; nextLunarCompute = 0; }
            if (!showMainMenu && navigateToMoon && !lunarPlanLocked && lunarPlan != null && lunarPlan.Ready && lunarPlan.EnoughFuel &&
                rocket.CurrentThrust > 0 && Math.Abs(lunarBurnStartTime - clock.SimulationTimeSeconds) <= 30)
            { lunarPlanLocked = true; lunarBurnDeltaV = 0; }
            LimitSpeed();
            clock.SimulationSpeed = showMainMenu ? 0 : Math.Max(0, simulationSpeed);
            if (!showMainMenu) clock.Advance(Time.unscaledDeltaTime, dt =>
            {
                StorePreviousSimulationState();
                double massBefore = rocket.MassKg;
                var activeStage = rocket.Stages.Count > 0 ? rocket.Stages[0] : null;
                bool burning = lunarPlanLocked && rocket.CurrentThrust > 0;
                var thrustDirection = new DoubleVector2(Math.Cos(rocket.OrientationRadians), Math.Sin(rocket.OrientationRadians));
                double alignment = lunarPlan != null ? Math.Max(0, CollisionManager.Dot(thrustDirection, lunarPlan.BurnDirection)) : 0;
                rocket.Advance(dt);
                if (burning && activeStage != null && rocket.MassKg > 0 && rocket.MassKg < massBefore)
                    lunarBurnDeltaV += activeStage.Engine.SpecificImpulseSeconds * RocketEngine.StandardGravity * Math.Log(massBefore / rocket.MassKg) * alignment;
                CaptureCurrentSimulationState();
            }, () => { LimitSpeed(); return true; });
            UpdateSounds();
            if (!showMainMenu) UpdateLunarPlan();
            if (!showMainMenu && showMap && Time.unscaledTime >= nextPredictionTime)
            {
                nextPredictionTime = Time.unscaledTime + 1f;
                double rocketDragArea = rocket.Stages.Count > 0
                    ? rocket.Stages[0].DragCoefficient * rocket.Stages[0].FrontalAreaSquareMeters : 50;
                rocketDragArea += rocket.ParachuteDragArea;
                if (cheatNoDrag) rocketDragArea = 0;
                rocketPrediction = rocket.State == ContactState.Flying
                    ? OrbitPredictor.Predict(system, 1, rocket.Position, rocket.Velocity, rocket.MassKg, rocketDragArea, 481,
                        !cheatNoDrag && rocket.Stages.Count == 0 && rocket.CapsuleMassKg > 0 ? rocket.CreateParachuteDragPrediction() : null) : null;
                predictedPath = rocketPrediction != null ? rocketPrediction.Points : new List<DoubleVector2>();
                detachedPredictedPaths.Clear();
                stagePredictions.Clear();
                foreach (var detached in system.DetachedStages)
                {
                    var prediction = detached.State == ContactState.Flying
                        ? OrbitPredictor.Predict(system, 1, detached.Position, detached.Velocity,
                            detached.Stage.MassKg, detached.Stage.DragCoefficient * detached.Stage.FrontalAreaSquareMeters, 481, null, true) : null;
                    stagePredictions.Add(prediction);
                    detachedPredictedPaths.Add(prediction != null ? prediction.Points : new List<DoubleVector2>());
                }
            }
            float interpolationAlpha = (float)clock.InterpolationAlpha;
            var origin = InterpolateBodyPosition(1, interpolationAlpha);
            renderedEarthPosition = origin;
            renderedRocketPosition = InterpolateRocketPosition(interpolationAlpha);
            float currentRotation = InterpolateBodyRotation(1, interpolationAlpha);

            renderedEarthRotation = currentRotation;
            float earthDeltaDegrees = Mathf.DeltaAngle(previousEarthRotation * Mathf.Rad2Deg, currentRotation * Mathf.Rad2Deg);
            double cameraAltitudeBeforeMove = cameraOffset.magnitude / UnitsPerMeter - system.Bodies[1].RadiusMeters;
            var followedPosition = selectedStage >= 0 && selectedStage < system.DetachedStages.Count ? InterpolateDetachedPosition(selectedStage, interpolationAlpha) : renderedRocketPosition;
            double savedCameraAltitude = followRocket ? (followedPosition - origin).Magnitude - system.Bodies[1].RadiusMeters : savedCameraOffset.magnitude / UnitsPerMeter - system.Bodies[1].RadiusMeters;
            if (!showMap && cameraAltitudeBeforeMove < 100000)
            {
                cameraRotationDegrees = Mathf.Repeat(cameraRotationDegrees + earthDeltaDegrees, 360f);
                if (!followRocket)
                {
                    float delta = earthDeltaDegrees * Mathf.Deg2Rad;
                    float c = Mathf.Cos(delta), sn = Mathf.Sin(delta);
                    cameraOffset = new Vector2(c * cameraOffset.x - sn * cameraOffset.y, sn * cameraOffset.x + c * cameraOffset.y);
                }
            }
            else if (showMap && savedCameraAltitude < 100000)
            {
                cameraRotationDegrees = Mathf.Repeat(cameraRotationDegrees + earthDeltaDegrees, 360f);
                if (!followRocket)
                {
                    float delta = earthDeltaDegrees * Mathf.Deg2Rad;
                    float c = Mathf.Cos(delta), sn = Mathf.Sin(delta);
                    savedCameraOffset = new Vector2(c * savedCameraOffset.x - sn * savedCameraOffset.y, sn * savedCameraOffset.x + c * savedCameraOffset.y);
                }
            }
            previousEarthRotation = currentRotation;
            if (!showMainMenu) HandleCameraInput();
            if (!showMap && followRocket) { var focus = ToView((selectedStage >= 0 && selectedStage < system.DetachedStages.Count ? InterpolateDetachedPosition(selectedStage, interpolationAlpha) : renderedRocketPosition) - origin); cameraOffset = new Vector2(focus.x, focus.y); }
            var mapFocusPosition = mapFollowStage >= 0 && mapFollowStage < system.DetachedStages.Count
                ? InterpolateDetachedPosition(mapFollowStage, interpolationAlpha) : renderedRocketPosition;
            if (showMap && mapFollowRocket) { var focus = ToView(mapFocusPosition - origin); cameraOffset = new Vector2(focus.x, focus.y); }
            // Keep the following camera origin in double precision until after
            // subtraction, so a metre-sized sprite does not jitter at orbital distances.
            double newOriginX = cameraOffset.x, newOriginY = cameraOffset.y;
            if ((!showMap && followRocket) || (showMap && mapFollowRocket))
            {
                var focusPosition = showMap ? mapFocusPosition : followedPosition;
                var relativeFocus = focusPosition - origin;
                newOriginX = -relativeFocus.Y * UnitsPerMeter;
                newOriginY = relativeFocus.X * UnitsPerMeter;
            }
            var originShift = new Vector2((float)(newOriginX - renderOriginX), (float)(newOriginY - renderOriginY));
            renderOriginX = newOriginX; renderOriginY = newOriginY;
            renderOrigin = new Vector2((float)newOriginX, (float)newOriginY);
            ShiftWorldParticles(smokeParticles, originShift);
            ShiftWorldParticles(groundSmokeParticles, originShift);
            ShiftWorldParticles(explosionFireParticles, originShift);
            ShiftWorldParticles(explosionSmokeParticles, originShift);
            ShiftWorldParticles(explosionDebrisParticles, originShift);
            view.orthographicSize = cameraZoom;
            if (!showMap) KeepViewUpright(origin, interpolationAlpha);
            view.transform.rotation = Quaternion.Euler(0, 0, showMap ? 0 : cameraRotationDegrees);
            double cameraAltitude = Math.Max(0, cameraOffset.magnitude / UnitsPerMeter - system.Bodies[1].RadiusMeters);
            float sky = showMap ? 0f : (float)Math.Exp(-cameraAltitude / 14000.0);
            view.backgroundColor = Color.Lerp(new Color(.004f, .006f, .016f), new Color(.16f, .38f, .68f), sky);
            for (int i = 0; i < visuals.Length; i++) {
                visuals[i].position = ToRenderPosition(InterpolateBodyPosition(i, interpolationAlpha) - origin);
                float diameter = (float)(2 * system.Bodies[i].RadiusMeters * UnitsPerMeter);
                visuals[i].localScale = new Vector3(diameter, diameter, 1);

                visuals[i].rotation = Quaternion.Euler(0, 0, InterpolateBodyRotation(i, interpolationAlpha) * Mathf.Rad2Deg);
            }
            view.transform.position = new Vector3(0, 0, -10);
            starField.position = new Vector3(0, 0, 5f);
            starField.localScale = new Vector3(cameraZoom * view.aspect, cameraZoom, 1f);
            starField.rotation = view.transform.rotation;
            starField.gameObject.SetActive(sky < .25f);
            atmosphere.position = new Vector3(visuals[1].position.x, visuals[1].position.y, -0.01f);
            atmosphere.localScale = visuals[1].localScale;
            float spin = currentRotation;
            float groundRadius = (float)(system.Bodies[1].RadiusMeters * UnitsPerMeter);
            // Placed with full precision, exactly on the ground.
            double site = PreciseBodyRotation(1, interpolationAlpha);
            launchTower.position = ToRenderPosition(InterpolateBodyPosition(1, interpolationAlpha) - origin + new DoubleVector2(Math.Cos(site), Math.Sin(site)) * system.Bodies[1].RadiusMeters) + new Vector3(0, 0, -.2f);
            launchTower.rotation = Quaternion.Euler(0, 0, (float)(site * 180 / Math.PI));
            launchTower.gameObject.SetActive(!showMap);
            rocketVisual.position = ToRenderPosition(renderedRocketPosition - origin) + new Vector3(0, 0, -0.3f);
            rocketVisual.rotation = Quaternion.Euler(0, 0, InterpolateRocketOrientation(interpolationAlpha) * Mathf.Rad2Deg);
            rocketVisual.gameObject.SetActive(!showMap && rocket.State != ContactState.BurnedUp && rocket.State != ContactState.Crashed);
            UpdateExhaustParticles(origin, renderedRocketPosition, interpolationAlpha);
            var leftJet = rocketVisual.Find("Stuurstraal links");
            var rightJet = rocketVisual.Find("Stuurstraal rechts");
            bool jetsEnabled = rocket.CanSteerCapsule && activeDesign.Top.Has(PartKind.Capsule) && DrivenRover == null && !showMap;
            if (leftJet != null) leftJet.gameObject.SetActive(jetsEnabled && TurnInput < 0);
            if (rightJet != null) rightJet.gameObject.SetActive(jetsEnabled && TurnInput > 0);
            TurnWheels(wheels, rocket.WheelDistance);
            for (int i = 0; i < detachedWheels.Count; i++) TurnWheels(detachedWheels[i], system.DetachedStages[i].WheelDistance);
            legs.Update(rocket.LegsOut, Time.unscaledDeltaTime);
            for (int i = 0; i < detachedVisuals.Count; i++)
            {
                detachedVisuals[i].position = ToRenderPosition(InterpolateDetachedPosition(i, interpolationAlpha) - origin) + new Vector3(0, 0, -.3f);
                detachedVisuals[i].rotation = Quaternion.Euler(0, 0, Mathf.LerpAngle((float)previousDetachedOrientations[i] * Mathf.Rad2Deg, (float)currentDetachedOrientations[i] * Mathf.Rad2Deg, interpolationAlpha));
                var stage = system.DetachedStages[i];
                detachedVisuals[i].gameObject.SetActive(!showMap && stage.State != ContactState.BurnedUp && stage.State != ContactState.Crashed);
                if (stage.State == ContactState.Crashed && !explodedStages.Contains(stage))
                {
                    explodedStages.Add(stage);
                    EmitExplosion(stage.Position, stage.Velocity, stage.ImpactSpeedMetersPerSecond, stage.Stage.FuelKg);
                }
                var earth = system.Bodies[1];
                var relative = stage.Position - earth.Position;
                var velocity = stage.Velocity - CollisionManager.SurfaceVelocity(earth, relative);
                float intensity = (float)ReentryVisual.Intensity(relative.Magnitude - earth.RadiusMeters, relative, velocity);
                var heating = detachedReentryVisuals[i];
                heating.Transform.gameObject.SetActive(!showMap && stage.State == ContactState.Flying && intensity > .02f);
                if (heating.Transform.gameObject.activeSelf)
                {
                    float stageLength = (float)stage.Stage.LengthMeters;
                    float stageWidth = 6f;
                    SetReentryVisual(heating, InterpolateDetachedPosition(i, interpolationAlpha), origin,
                        velocity, stage.OrientationRadians, stageLength, stageWidth, intensity, stageLength > 20f ? -2 : -1);
                }
            }
            UpdateReentryVisual(origin, renderedRocketPosition);
            UpdateParachuteAndExplosion(origin, renderedRocketPosition);
            UpdateGround(origin, interpolationAlpha);
        }
        private void UpdateLunarPlan()
        {
            if (!navigateToMoon || lunarPlanLocked) return;
            if (lunarTask != null)
            {
                // A few milliseconds per frame, so the game keeps running smoothly, also in a browser.
                LunarTransferPlan found = null; bool busy = true;
                lunarWatch.Restart();
                while (busy && found == null && lunarWatch.ElapsedMilliseconds < 5)
                {
                    busy = lunarTask.MoveNext();
                    if (busy) found = lunarTask.Current;
                }
                if (busy && found == null) return;
                lunarTask = null;
                if (lunarTaskGeneration == lunarGeneration && rocket.State == ContactState.Flying &&
                    Math.Abs(rocket.MassKg - lunarTaskMass) < Math.Max(1, lunarTaskMass * .005))
                {
                    lunarPlan = found; lunarError = null;
                    lunarBurnStartTime = lunarTaskEpoch + lunarPlan.WaitSeconds - lunarPlan.BurnSeconds / 2;
                }
            }
            if (rocket.State != ContactState.Flying || Time.unscaledTime < nextLunarCompute) return;
            if (lunarPlan != null && lunarPlan.Ready && lunarPlan.NumericallyVerified &&
                lunarBurnStartTime - clock.SimulationTimeSeconds < 45 && lunarBurnStartTime >= clock.SimulationTimeSeconds) return;
            var bodies = new List<CelestialBody>();
            foreach (var b in system.Bodies)
                bodies.Add(new CelestialBody(b.Name, b.MassKg, b.RadiusMeters, b.Mu, b.RotationRateRadiansPerSecond, b.Position, b.Velocity));
            var position = rocket.Position; var velocity = rocket.Velocity;
            var snapshot = new GravitySystem(bodies, position, velocity);
            var originalStage = rocket.Stages.Count > 0 ? rocket.Stages[0] : null;
            var stage = originalStage == null ? null : new RocketStage(originalStage.DryMassKg, originalStage.FuelKg,
                originalStage.EngineCount, originalStage.Engine.MaximumThrustNewtons, originalStage.Engine.SpecificImpulseSeconds,
                originalStage.DragCoefficient, originalStage.FrontalAreaSquareMeters);
            lunarTaskEpoch = clock.SimulationTimeSeconds; lunarTaskMass = rocket.MassKg; lunarTaskGeneration = lunarGeneration;
            double mass = lunarTaskMass;
            nextLunarCompute = Time.unscaledTime + 10;
            lunarTask = LunarTransferSolver.Steps(snapshot, 1, 2, position, velocity, mass, stage).GetEnumerator();
        }
        private void UpdateGround(DoubleVector2 origin, float interpolationAlpha)
        {
            int nearest = rocket.HeightAbove(system.Bodies[2]) < rocket.HeightAbove(system.Bodies[1]) ? 2 : 1;
            var center = InterpolateBodyPosition(nearest, interpolationAlpha) - origin;
            float seconds = simulationSpeed > 0 ? Mathf.Min(Time.unscaledDeltaTime, .05f) : 0;
            ground.Update(!showMap, nearest == 1, -center.Y * UnitsPerMeter - renderOriginX, center.X * UnitsPerMeter - renderOriginY,
                system.Bodies[nearest].RadiusMeters, PreciseBodyRotation(nearest, interpolationAlpha), cameraZoom, view.aspect, seconds, system.ElapsedSeconds - .1 * (1 - interpolationAlpha));
            float glow = visuals[0].localScale.x * (1 + .025f * Mathf.Sin(Time.unscaledTime * .8f));
            sunGlow.position = visuals[0].position + new Vector3(0, 0, .02f); sunGlow.localScale = new Vector3(glow, glow, 1);
            sunGlow.rotation = Quaternion.Euler(0, 0, Time.unscaledTime * .6f);

            bool wet = IsInWater(rocket.State, rocket.Position);
            if (wet && !rocketWasInWater) Splash(rocket.Position, rocket.ImpactSpeedMetersPerSecond);
            rocketWasInWater = wet;
            if (rocket.State == ContactState.Floating) MakeFoam(rocket.Position, rocket.Velocity);
            for (int i = 0; i < system.DetachedStages.Count; i++)
            {
                var stage = system.DetachedStages[i];
                if (!IsInWater(stage.State, stage.Position)) continue;
                if (!wetStages.Contains(stage)) { wetStages.Add(stage); Splash(stage.Position, stage.ImpactSpeedMetersPerSecond); }
                if (stage.State == ContactState.Floating) MakeFoam(stage.Position, stage.Velocity);
            }
        }
        private bool IsInWater(ContactState state, DoubleVector2 position) => state == ContactState.Floating ||
            state == ContactState.Crashed && EarthSurface.IsWater(system.Bodies[1], position - system.Bodies[1].Position) && (position - system.Bodies[1].Position).Magnitude < system.Bodies[1].RadiusMeters + 100;
        private void Splash(DoubleVector2 position, double speed)
        {
            ground.Splash(EarthSurface.Distance(system.Bodies[1], position - system.Bodies[1].Position), (float)speed / 14);
            sounds.Play(Sound.Splash, Mathf.Clamp((float)speed / 15, .35f, 1));
        }
        private void MakeFoam(DoubleVector2 position, DoubleVector2 velocity)
        {
            var earth = system.Bodies[1]; var relative = position - earth.Position;
            ground.Foam(EarthSurface.Distance(earth, relative), .02f + .06f * (float)(velocity - CollisionManager.SurfaceVelocity(earth, relative)).Magnitude);
        }
        private void UpdateSounds()
        {
            bool active = !showMainMenu && simulationSpeed > 0;
            bool turning = TurnInput != 0 && DrivenRover == null && HasCapsule && rocket.State == ContactState.Flying;
            bool steering = turning && rocket.CanSteerCapsule;
            sounds.Update(rocket, system.Bodies[1], active, cheatNoDrag, rocket.State == ContactState.Flying ? reentryIntensity : 0, steering,
                EarthSurface.IsWater(system.Bodies[1], rocket.Position - system.Bodies[1].Position));
        }
        private void CaptureCurrentSimulationState()
        {
            for (int i = 0; i < system.Bodies.Count; i++)
            {
                currentBodyPositions[i] = system.Bodies[i].Position;
                currentBodyRotations[i] = system.Bodies[i].RotationRadians;
            }
            for (int i = 0; i < system.DetachedStages.Count; i++) { currentDetachedPositions[i] = system.DetachedStages[i].Position; currentDetachedOrientations[i] = system.DetachedStages[i].OrientationRadians; }
            currentRocketPosition = rocket.Position;
            currentRocketOrientation = rocket.OrientationRadians;
        }
        private void StorePreviousSimulationState()
        {
            Array.Copy(currentBodyPositions, previousBodyPositions, currentBodyPositions.Length);
            Array.Copy(currentBodyRotations, previousBodyRotations, currentBodyRotations.Length);
            for (int i = 0; i < currentDetachedPositions.Count; i++) { previousDetachedPositions[i] = currentDetachedPositions[i]; previousDetachedOrientations[i] = currentDetachedOrientations[i]; }
            previousRocketPosition = currentRocketPosition;
            previousRocketOrientation = currentRocketOrientation;
        }
        private DoubleVector2 InterpolateBodyPosition(int index, double alpha) =>
            previousBodyPositions[index] + (currentBodyPositions[index] - previousBodyPositions[index]) * alpha;
        private float InterpolateBodyRotation(int index, float alpha) =>
            Mathf.LerpAngle((float)(previousBodyRotations[index] * Mathf.Rad2Deg), (float)(currentBodyRotations[index] * Mathf.Rad2Deg), alpha) * Mathf.Deg2Rad;
        private double PreciseBodyRotation(int index, double alpha)
        {
            double turned = currentBodyRotations[index] - previousBodyRotations[index];
            return previousBodyRotations[index] + Math.Atan2(Math.Sin(turned), Math.Cos(turned)) * alpha;
        }
        private DoubleVector2 InterpolateDetachedPosition(int index, double alpha) =>
            previousDetachedPositions[index] + (currentDetachedPositions[index] - previousDetachedPositions[index]) * alpha;
        private DoubleVector2 InterpolateRocketPosition(double alpha) =>
            previousRocketPosition + (currentRocketPosition - previousRocketPosition) * alpha;
        private float InterpolateRocketOrientation(float alpha) =>
            Mathf.LerpAngle((float)(previousRocketOrientation * Mathf.Rad2Deg), (float)(currentRocketOrientation * Mathf.Rad2Deg), alpha) * Mathf.Deg2Rad;
        // In the air or low above the moon.
        private bool NearSurface => rocket.HeightAbove(system.Bodies[1]) < 100000 || rocket.HeightAbove(system.Bodies[2]) < 20000;
        private int SpeedLimit => rocket.EnginesOn || rocket.Moving || system.DetachedStages.Exists(d => d.Moving) || rocket.ParachuteDeployed && rocket.State == ContactState.Flying ? 3 : rocket.State == ContactState.Flying && NearSurface ? 4 : speeds.Length - 1;
        // Runs after every step: entering the atmosphere returns to normal speed and drops the steps that still waited.
        private void LimitSpeed()
        {
            bool near = NearSurface;
            if (near && wasInSpace && speedIndex > 1) SetSpeedIndex(1);
            wasInSpace = !near;
            if (speedIndex > SpeedLimit) SetSpeedIndex(SpeedLimit);
        }
        private void SetSpeedIndex(int requested)
        {
            int selected = Mathf.Clamp(requested, 0, SpeedLimit);
            float chosen = speeds[selected];
            if (chosen < simulationSpeed) clock.DiscardPendingSteps();
            speedIndex = selected;
            simulationSpeed = chosen;
        }
        private void UpdateReentryVisual(DoubleVector2 origin, DoubleVector2 rocketPosition)
        {
            var earth = system.Bodies[1];
            var relativePosition = rocket.Position - earth.Position;
            var airVelocity = CollisionManager.SurfaceVelocity(earth, relativePosition);
            var relativeVelocity = rocket.Velocity - airVelocity;
            reentryIntensity = (float)ReentryVisual.Intensity(rocket.HeightAbove(earth), relativePosition, relativeVelocity);
            bool visible = !showMap && rocket.State == ContactState.Flying && reentryIntensity > 0.02f;
            reentryFlame.Transform.gameObject.SetActive(visible);
            if (!visible) return;
            double angle = InterpolateRocketOrientation((float)clock.InterpolationAlpha);
            SetReentryVisual(reentryFlame, rocketPosition, origin, relativeVelocity, angle,
                rocket.LengthMeters, rocket.Stages.Count > 1 ? 6.3f : rocket.Stages.Count == 1 ? 4.5f : 4f, reentryIntensity, rocket.Stages.Count);
        }
        private void SetReentryVisual(ShapeMesh plasma, DoubleVector2 basePosition, DoubleVector2 origin,
            DoubleVector2 velocity, double orientation, double length, double width, float intensity, int stageCount)
        {
            double speed = velocity.Magnitude;
            if (speed <= 0) return;
            // Local x is to the rocket's right and local y points toward its nose.
            var axis = new DoubleVector2(Math.Cos(orientation), Math.Sin(orientation));
            var right = new DoubleVector2(axis.Y, -axis.X);
            var flow = new Vector2((float)(CollisionManager.Dot(velocity, right) / speed),
                (float)(CollisionManager.Dot(velocity, axis) / speed));
            var leftEdge = plasmaLeftEdge; var rightEdge = plasmaRightEdge;
            leftEdge.Clear(); rightEdge.Clear();
            float y = 0;
            if (stageCount < 0)
                AppendPlasmaContour(leftEdge, rightEdge, new float[] { -(float)width / 2, (float)width / 2, -(float)width / 2, (float)width / 2 }, 0, (float)length);
            else
            {
                for (int i = 0; i < stageCount; i++)
                {
                    var stage = activeDesign.Stages[activeDesign.Stages.Count - stageCount + i];
                    float height = (float)stage.Height;
                    float left = (float)stage.Left, rightmost = (float)stage.Right;
                    if (rocket.Stages[i].Boosters != null) foreach (var side in stage.Sides) { left = Mathf.Min(left, (float)(side.X + side.Left)); rightmost = Mathf.Max(rightmost, (float)(side.X + side.Right)); }
                    AppendPlasmaContour(leftEdge, rightEdge, new float[] { left, rightmost, Mathf.Min(left, 0) * .6f - .9f, Mathf.Max(rightmost, 0) * .6f + .9f, -2.4f, 2.4f }, y, height);
                    y += height;
                }
                AppendPlasmaContour(leftEdge, rightEdge, new float[] { -2.25f, 2.25f, -2.25f, 2.25f, -1.2f, 1.2f }, y, (float)activeDesign.TopHeight);
            }
            leftEdge.AddRange(rightEdge);
            PlasmaView.Draw(plasma, leftEdge, flow, intensity, Time.time);
            plasma.Apply();
            var visual = plasma.Transform;
            visual.position = ToRenderPosition(basePosition - origin) + new Vector3(0, 0, -.25f);
            visual.rotation = Quaternion.Euler(0, 0, (float)orientation * Mathf.Rad2Deg);
            visual.localScale = new Vector3((float)UnitsPerMeter, (float)UnitsPerMeter, 1);
        }
        private static void AppendPlasmaContour(List<Vector2> left, List<Vector2> right, float[] profile, float bottom, float height)
        {
            int count = profile.Length / 2;
            for (int i = 0; i < count; i++)
            {
                float y = bottom + height * (i + .5f) / count;
                left.Add(new Vector2(profile[i * 2], y));
                right.Add(new Vector2(profile[i * 2 + 1], y));
            }
        }
        private void UpdateParachuteAndExplosion(DoubleVector2 origin, DoubleVector2 position)
        {
            var earth = system.Bodies[1];
            var relativePosition = rocket.Position - earth.Position;
            var relativeVelocity = rocket.Velocity - CollisionManager.SurfaceVelocity(earth, relativePosition);
            var up = ToView(ReentryVisual.CanopyDirection(relativeVelocity, relativePosition));
            double orientation = InterpolateRocketOrientation((float)clock.InterpolationAlpha);
            // The lines are fixed to the parachute part, wherever it sits in the rocket.
            var pack = new DoubleVector2(Math.Cos(orientation), Math.Sin(orientation)) * activeDesign.ParachutePlace.Y + new DoubleVector2(Math.Sin(orientation), -Math.Cos(orientation)) * activeDesign.ParachutePlace.X;
            var canopy = parachute.Transform;
            canopy.position = ToRenderPosition(position + pack - origin) + new Vector3(0, 0, -.32f);
            canopy.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg);
            canopy.localScale = new Vector3((float)UnitsPerMeter, (float)UnitsPerMeter, 1);
            bool open = !showMap && rocket.ParachuteDeployed && rocket.State == ContactState.Flying;
            canopy.gameObject.SetActive(open);
            if (open)
            {
                // The right end of the holder, seen from the turned canopy.
                var end = activeDesign.ParachuteCorner(1) - activeDesign.ParachutePlace;
                var corner = Quaternion.Inverse(canopy.rotation) * Quaternion.Euler(0, 0, (float)orientation * Mathf.Rad2Deg) * new Vector3((float)end.X, (float)end.Y, 0);
                parachute.Draw((float)rocket.ParachuteInflation, (float)renderedParticleTime, corner);
            }
            if (rocket.ParachuteDeployed && !holderEmpty) { RocketPartPainter.EmptyParachutes(rocketVisual); holderEmpty = true; }

            // The core stores the actual contact point as the crashed rocket position.
            // Convert relative to the current Earth so body interpolation cannot move
            // the initial flash away from the contact point.
            if (rocket.State == ContactState.Crashed && explosionStart < 0)
            {
                explosionStart = renderedParticleTime;
                double fuel = 0;
                foreach (var stage in rocket.Stages) fuel += stage.FuelKg;
                EmitExplosion(rocket.Position, rocket.Velocity, rocket.ImpactSpeedMetersPerSecond, fuel);
            }

        }
        private void EmitExplosion(DoubleVector2 worldPosition, DoubleVector2 worldVelocity, double impactSpeed, double fuel)
        {
            if (explosionFireParticles == null || explosionSmokeParticles == null) return;
            sounds.Play(Sound.RocketExplosion);
            explosionStrength = Mathf.Clamp(.5f + .3f * Mathf.Sqrt((float)impactSpeed / 100f)
                + .5f * Mathf.Clamp01((float)(fuel / 50000)), .5f, 1.8f);
            var position = ToRenderPosition(worldPosition - system.Bodies[1].Position) + new Vector3(0, 0, -.4f);
            var nearest = system.Bodies[0]; double distance = double.MaxValue;
            foreach (var body in system.Bodies)
            {
                double height = Math.Abs((worldPosition - body.Position).Magnitude - body.RadiusMeters);
                if (height < distance) { nearest = body; distance = height; }
            }
            var normal = ToView(worldPosition - nearest.Position).normalized;
            var baseVelocity = ToView(worldVelocity - system.Bodies[1].Velocity);
            EmitExplosionBurst(explosionFireParticles, position, baseVelocity, normal, 70, 18 * explosionStrength, 70 * explosionStrength);
            EmitExplosionBurst(explosionSmokeParticles, position, baseVelocity, normal, 55, 5 * explosionStrength, 35 * explosionStrength);
            EmitExplosionBurst(explosionDebrisParticles, position, baseVelocity, normal, 45, 12 * explosionStrength, 95 * explosionStrength);
        }
        private static void EmitExplosionBurst(ParticleSystem particles, Vector3 position, Vector3 baseVelocity,
            Vector3 normal, int count, float minSpeed, float maxSpeed)
        {
            var tangent = new Vector3(normal.y, -normal.x, 0);
            for (int i = 0; i < count; i++)
            {
                float angle = UnityEngine.Random.Range(-Mathf.PI / 2, Mathf.PI / 2);
                var direction = normal * Mathf.Cos(angle) + tangent * Mathf.Sin(angle);
                var parameters = new ParticleSystem.EmitParams();
                parameters.position = position;
                parameters.velocity = baseVelocity + direction * (UnityEngine.Random.Range(minSpeed, maxSpeed) * (float)UnitsPerMeter);
                particles.Emit(parameters, 1);
            }
        }
        private static Texture2D CreateRocketMarker()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float halfWidth = (size - 1 - y) * .42f;
                bool inside = y >= 4 && Math.Abs(x - (size - 1) * .5f) <= halfWidth;
                texture.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
            texture.Apply(); return texture;
        }
        private void HandleRocketInput()
        {
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.spaceKey.wasPressedThisFrame) ToggleEngine();
                if (keys.fKey.wasPressedThisFrame) followRocket = !followRocket;
                if (keys.xKey.wasPressedThisFrame) SeparateStage();
                if (keys.gKey.wasPressedThisFrame) ToggleLegs();
                if (keys.vKey.wasPressedThisFrame && HasRovers) SwitchVehicle();
            }
            // On the ground the same keys drive the wheels.
            var rover = DrivenRover; bool steersRocket = HasCapsule && rover == null; foreach (var detached in system.DetachedStages) detached.Drive = detached == rover ? TurnInput : 0;
            rocket.Drive = steersRocket && rocket.OnGround ? TurnInput : 0;
            if (rocket.State == ContactState.BurnedUp) return;
            // Steering takes a capsule; engine and separation also work without one. The turning speed on the screen stays the same at every simulation speed.
            rocket.Steer = steersRocket ? TurnInput / Math.Max(1.0, simulationSpeed) : 0;
            rocket.Engine.Throttle += ThrottleInput * 0.35 * Time.unscaledDeltaTime;
        }
        private void ToggleLegs()
        {
            if (rocket.ToggleLegs()) sounds.Play(Sound.PartSnap, .8f);
        }
        // Pieces beside the rocket go first, then the lowest stage.
        private void SeparateStage()
        {
            double throttle = rocket.Engine.Throttle;
            var section = LowestSection; var pieces = rocket.SeparateBoosters(3);
            if (pieces != null)
            {
                for (int i = 0; i < pieces.Length; i++) { var side = section.Sides[i]; AddDetached(pieces[i], "Zijstuk " + (i + 1), side); }
                // Nothing is left of a section that only held side pieces.
                if (section.Parts.Count == 0) rocket.SeparateStage();
            }
            else
            {
                if (!activeDesign.CanSeparate(CurrentStage)) return;
                string name = "Trap " + (CurrentStage + 1);
                var detached = rocket.SeparateStage(2.0, section.Height);
                if (detached == null) return;
                AddDetached(detached, name, section);
                rocket.Engine.Throttle = throttle; enginesStarted = false;
                previousRocketPosition = currentRocketPosition = rocket.Position;
            }
            sounds.Play(Sound.StageSeparation, .9f);
            nextPredictionTime = 0;
            Destroy(rocketVisual.gameObject);
            rocketVisual = CreateRocketVisual(rocket.Stages.Count, out flame);
        }
        private void DrawPiece(Transform root, LegsView legs, RocketPiece piece, float x, float bottom)
        {
            RocketPartPainter.AddSprites(root, piece, x, bottom, engineSprites); legs.Add(piece, x, bottom); legs.Update(false, 0);
        }
        private static List<Transform> FindWheels(Transform root)
        {
            var found = new List<Transform>();
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>()) if (renderer.name == RocketPartPainter.TurningWheel) found.Add(renderer.transform);
            return found;
        }
        private static void TurnWheels(List<Transform> wheels, double distance)
        {
            foreach (var wheel in wheels) wheel.localRotation = Quaternion.Euler(0, 0, (float)(-distance / (RocketLayout.Cell / 2) * 180 / Math.PI % 360));
        }
        // Parts that are not attached stand on the ground beside the rocket.
        private void PlaceLoosePieces(double fuelMultiplier)
        {
            var earth = system.Bodies[1]; var places = activeDesign.LoosePlaces(); var up = rocket.Position - earth.Position; double angle = Math.Atan2(up.Y, up.X);
            for (int i = 0; i < places.Count; i++)
            {
                var piece = activeDesign.LoosePieces[i]; var stage = new RocketStage(Math.Max(1, piece.DryMass), piece.Fuel * fuelMultiplier, 1, 1, 1, .4, 15.9, piece.Height);
                var loose = DetachedStage.OnGround(stage, earth, angle - places[i] / earth.RadiusMeters); system.DetachedStages.Add(loose);
                AddDetached(loose, (piece.Has(PartKind.Wheel) && piece.Has(PartKind.Cabin) ? "Rover " : "Los stuk ") + (i + 1), piece);
            }
        }
        private void AddDetached(DetachedStage detached, string name, RocketPiece piece)
        {
            previousDetachedPositions.Add(detached.Position); currentDetachedPositions.Add(detached.Position); previousDetachedOrientations.Add(detached.OrientationRadians); currentDetachedOrientations.Add(detached.OrientationRadians);
            var root = new GameObject(name).transform;
            root.localScale = Vector3.one * (float)UnitsPerMeter;
            DrawPiece(root, new LegsView(root), piece, 0, 0); detached.MakeRover(piece); detachedWheels.Add(FindWheels(root));
            detachedVisuals.Add(root); detachedNames.Add(name);
            detachedReentryVisuals.Add(new ShapeMesh("Verhitting in de atmosfeer"));
        }
        private static string StatusText(ContactState state)
        {
            switch (state) { case ContactState.Grounded: return "op platform"; case ContactState.Flying: return "vliegt"; case ContactState.Floating: return "drijft"; case ContactState.Landed: return "geland"; case ContactState.BurnedUp: return "verbrand"; default: return "gecrasht"; }
        }
        private Transform CreateRocketVisual(int stageCount, out Transform flame)
        {
            var root = new GameObject("Raket en capsule").transform;
            root.localScale = Vector3.one * (float)UnitsPerMeter;
            float y = 0;
            legs = new LegsView(root); wheels.Clear(); holderEmpty = false;
            for (int i = 0; i < stageCount; i++)
            {
                var stage = activeDesign.Stages[activeDesign.Stages.Count - stageCount + i];
                DrawPiece(root, legs, stage, 0, y);
                if (rocket.Stages[i].Boosters != null)
                    foreach (var side in stage.Sides) DrawPiece(root, legs, side, (float)side.X, y + (float)side.Bottom);
                y += (float)stage.Height;
            }
            DrawPiece(root, legs, activeDesign.Top, 0, y);
            wheels.AddRange(FindWheels(root));
            var exhaust = new GameObject("Motoruitlaat"); exhaust.transform.SetParent(root, false);
            // Both stage images have their nozzle centered at approximately +0.02 m.
            exhaust.transform.localPosition = new Vector3(0, 0, 0);
            if (stageCount == 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    var jet = new GameObject(i == 0 ? "Stuurstraal links" : "Stuurstraal rechts");
                    jet.transform.SetParent(root, false);
                    jet.transform.localPosition = new Vector3(i == 0 ? -2.4f : 2.4f, 5f, 0);
                    jet.transform.localRotation = Quaternion.Euler(0, 0, i == 0 ? -90 : 90);
                    jet.transform.localScale = new Vector3(3.5f, 6, 1);
                    var jetRenderer = jet.AddComponent<SpriteRenderer>();
                    jetRenderer.sprite = CreateEngineFlameSprite(); jetRenderer.color = new Color(.8f, .9f, 1f, .9f); jetRenderer.sortingOrder = 2;
                    jet.SetActive(false);
                }
            }
            flame = exhaust.transform; return root;
        }
        // In front of everything in the world.
        private const int SmokeOrder = 20, FlameOrderAtSea = 7;
        private static ParticleSystem CreateExhaustParticles(bool smoke)
        {
            var go = new GameObject(smoke ? "Uitlaatrook" : "Uitlaatdeeltjes");
            var particles = go.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true; main.playOnAwake = false; main.maxParticles = 1800;
            main.startLifetime = smoke ? new ParticleSystem.MinMaxCurve(2.5f, 4f) : new ParticleSystem.MinMaxCurve(.35f, .8f);
            main.startSpeed = 0;
            main.startSize = smoke ? new ParticleSystem.MinMaxCurve(4f * (float)UnitsPerMeter, 10f * (float)UnitsPerMeter)
                : new ParticleSystem.MinMaxCurve(2f * (float)UnitsPerMeter, 6f * (float)UnitsPerMeter);
            var emission = particles.emission; emission.enabled = false;
            var shape = particles.shape; shape.enabled = false;
            var force = particles.forceOverLifetime; force.enabled = true; force.space = ParticleSystemSimulationSpace.World;
            var color = particles.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(smoke
                ? new[] { new GradientColorKey(new Color(.95f, .97f, 1), 0), new GradientColorKey(new Color(.72f, .79f, .88f), 1) }
                : new[] { new GradientColorKey(new Color(1f, .96f, .75f), 0), new GradientColorKey(new Color(1f, .3f, .03f), .45f), new GradientColorKey(new Color(.45f, .06f, .01f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.92f, smoke ? .04f : .12f), new GradientAlphaKey(smoke ? .8f : .5f, .6f), new GradientAlphaKey(0, 1) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float nx = (x + .5f) / 32f - 1, ny = (y + .5f) / 32f - 1;
                pixels[y * 64 + x] = smoke ? ExhaustView.Puff(nx, ny) : new Color(1, 1, 1, Mathf.Clamp01((1 - Mathf.Sqrt(nx * nx + ny * ny)) * 14));
            }
            texture.SetPixels(pixels); texture.Apply();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Sprites/Default")); renderer.material.mainTexture = texture;
            renderer.sortingOrder = SmokeOrder; renderer.flip = new Vector3(.5f, 0, 0);
            // Advance explicitly before emitting new particles so Unity cannot move
            // newborn particles one frame ahead of the interpolated rocket.
            particles.Play(); particles.Pause(); return particles;
        }
        private void UpdateExhaustParticles(DoubleVector2 origin, DoubleVector2 position, float interpolationAlpha)
        {
            if (exhaustFlames == null || smokeParticles == null) return;
            var earth = system.Bodies[1];
            var localPosition = rocket.Position - earth.Position;
            double altitude = localPosition.Magnitude - earth.RadiusMeters;
            bool firing = rocket.CurrentThrust > 0 && rocket.State != ContactState.Crashed && rocket.State != ContactState.BurnedUp;
            renderedParticleTime = clock.SimulationTimeSeconds + .1 * clock.InterpolationAlpha;
            double time = Math.Max(0, renderedParticleTime - lastParticleTime);
            lastParticleTime = renderedParticleTime;
            var gravity = ToView(system.GravityAt(rocket.Position) - system.GravityAt(earth.Position));
            AdvanceVisualParticles(smokeParticles, time, Vector3.zero);
            AdvanceVisualParticles(groundSmokeParticles, time, -groundSmokeNormal * (9.8f * (float)UnitsPerMeter));
            ResolveGroundSmoke(earth, time);
            AdvanceVisualParticles(explosionFireParticles, time, gravity);
            var smokeGravity = gravity;
            if (rocket.State == ContactState.Crashed && Math.Abs(altitude) < 1000)
                smokeGravity += ToView(localPosition / localPosition.Magnitude * 12);
            AdvanceVisualParticles(explosionSmokeParticles, time, smokeGravity);
            AdvanceVisualParticles(explosionDebrisParticles, time, gravity);
            double throttle = rocket.Engine.Throttle;
            float power = .35f + .65f * Mathf.Sqrt((float)throttle);
            float Scale(PlacedPart engine) => Mathf.Clamp((float)RocketDesign.Engines[engine.Part.Value].Width / 5.2f, .35f, 1.2f) * power;
            nozzles.Clear(); float plumeScale = .5f;
            foreach (var engine in AttachedEngines(true))
            {
                if (!firing) break;
                // The nozzle swivels around the mounting at the top of the engine.
                var axis = engine.Part.Turn(0, 1); var straight = new Vector2((float)axis.X, (float)axis.Y); float sin = Mathf.Sin((float)rocket.Gimbal), cos = Mathf.Cos((float)rocket.Gimbal), tall = (float)engine.Part.Part.Height;
                var back = -new Vector2(straight.x * cos + straight.y * sin, straight.y * cos - straight.x * sin); var place = engine.Place + straight * (tall * .43f) + back * (tall * .93f);
                nozzles.Add((place, back, Scale(engine.Part), RocketDesign.Engines[engine.Part.Part.Value], DistanceToGround(place, back))); plumeScale = Mathf.Max(plumeScale, Scale(engine.Part));
            }
            double atmosphere = Math.Max(0, Math.Min(1, Math.Exp(-Math.Max(0, altitude) / 15000)));
            smokeParticleBudget = firing && altitude > -500 && altitude < 100000
                ? Math.Min(120, smokeParticleBudget + time * (20 + 75 * throttle) * atmosphere) : 0;
            var vehicleVelocity = ToView(rocket.Velocity - earth.Velocity);
            // Use the same rendered nozzle as the flame, including interpolation and
            // stage changes. Flame follows the nozzle; emitted smoke stays in the world.
            var nozzlePosition = flame.position;
            double smokeBudget = smokeParticleBudget;
            DrawExhaust((float)throttle, (float)atmosphere);
            UpdateEngineGlow(firing, (float)throttle, (float)time);
            var airVelocity = ToView(CollisionManager.SurfaceVelocity(earth, localPosition) - earth.Velocity);
            foreach (var nozzle in nozzles)
            {
                smokeParticleBudget = smokeBudget;
                // TransformDirection ignores the tiny visual scale used for world units.
                var place = nozzlePosition + rocketVisual.TransformDirection(nozzle.Place) * (float)UnitsPerMeter; Vector2 back = rocketVisual.TransformDirection(nozzle.Back);
                float half = FlameHalf(nozzle.Engine), length = Mathf.Min(nozzle.Ground, ExhaustView.LengthOf(half, (float)throttle, (float)atmosphere));
                EmitSmoke(ref smokeParticleBudget, place, airVelocity, back, nozzle.Scale, half, length);
            }
            EmitGroundSmoke(earth, localPosition, firing, throttle, plumeScale, time);
        }
        private CelestialBody NearestBody => rocket.HeightAbove(system.Bodies[2]) < 1000000 ? system.Bodies[2] : system.Bodies[1];
        // Straight up and along the ground, seen from the rocket.
        private Vector2 Upward(DoubleVector2 up)
        {
            var axis = new DoubleVector2(Math.Cos(rocket.OrientationRadians), Math.Sin(rocket.OrientationRadians));
            return new Vector2((float)CollisionManager.Dot(up, new DoubleVector2(axis.Y, -axis.X)), (float)CollisionManager.Dot(up, axis));
        }
        private Vector2 GroundDirection() { var place = rocket.Position - NearestBody.Position; var up = Upward(place / place.Magnitude); return new Vector2(up.y, -up.x); }
        // From a nozzle to the ground, in the direction of the flame.
        private float DistanceToGround(Vector2 nozzle, Vector2 back)
        {
            var body = NearestBody; var axis = new DoubleVector2(Math.Cos(rocket.OrientationRadians), Math.Sin(rocket.OrientationRadians));
            var place = rocket.Position + axis * nozzle.y + new DoubleVector2(axis.Y, -axis.X) * nozzle.x - body.Position; double distance = place.Magnitude; float down = -Vector2.Dot(back, Upward(place / distance));
            // Flames go through water, down to the sea floor.
            double level = EarthSurface.IsWater(body, place) ? -Terrain.SeaDepth(EarthSurface.Distance(body, place)) : Terrain.Height(body, place);
            return down > .1f ? Mathf.Max(.05f, (float)(distance - body.RadiusMeters - level) / down) : float.MaxValue;
        }
        private static float FlameHalf(RocketDesign.EngineSpec engine) => (float)engine.Width * .44f;
        // The flames follow the nozzles exactly, and spread out where they meet the ground.
        private void DrawExhaust(float throttle, float air)
        {
            bool visible = nozzles.Count > 0 && !showMap; exhaustFlames.Transform.gameObject.SetActive(visible);
            if (!visible) return;
            exhaustFlames.Transform.SetPositionAndRotation(rocketVisual.position, rocketVisual.rotation); exhaustFlames.Transform.localScale = new Vector3((float)UnitsPerMeter, (float)UnitsPerMeter, 1);
            exhaustFlames.Clear();
            if (NearestBody != system.Bodies[1]) air = 0;
            // At sea the flames are drawn over the water, so they keep their own colours.
            exhaustFlames.Order = EarthSurface.IsWater(NearestBody, rocket.Position - NearestBody.Position) ? FlameOrderAtSea : 0;
            var along = GroundDirection(); int seed = 0;
            foreach (var nozzle in nozzles)
                ExhaustView.Draw(exhaustFlames, nozzle.Place, nozzle.Back, FlameHalf(nozzle.Engine), throttle, air, nozzle.Engine.SeaLevel < 1, nozzle.Ground, along, (float)(renderedParticleTime % 1000), seed += 5);
            exhaustFlames.Apply();
        }
        // Engines swivel to steer, slowly become red hot while they burn, and cool down again afterwards.
        private void UpdateEngineGlow(bool firing, float throttle, float seconds)
        {
            engineSprites.RemoveAll(e => e.Gone);
            var updated = new HashSet<PlacedPart>();
            foreach (var sprite in engineSprites)
            {
                engineHeat.TryGetValue(sprite.Engine, out float heat);
                bool burning = firing && rocket.EnginesOn && burningEngines.Contains(sprite.Engine);
                if (updated.Add(sprite.Engine))
                {
                    engineHeat[sprite.Engine] = heat = Mathf.Lerp(heat, burning ? .3f + .7f * throttle : 0, 1 - Mathf.Exp(-seconds / (burning ? 18 : 30)));
                }
                var color = Color.Lerp(new Color(.7f, .07f, .03f), new Color(1, .42f, .1f), Mathf.InverseLerp(.45f, 1, heat)); color.a = Mathf.InverseLerp(.2f, .85f, heat) * .92f;
                sprite.Glow.color = color; sprite.Swivel(burning ? (float)rocket.Gimbal : 0);
            }
        }
        private void EmitGroundSmoke(CelestialBody earth, DoubleVector2 localPosition, bool firing,
            double throttle, float plumeScale, double seconds)
        {
            var axis = new DoubleVector2(Math.Cos(rocket.OrientationRadians), Math.Sin(rocket.OrientationRadians));
            double range = 110 * plumeScale;
            var end = localPosition - axis * range;
            double groundRadius = earth.RadiusMeters + Terrain.Height(earth, localPosition);
            if (!firing || !CollisionManager.IntersectSurface(localPosition, end, groundRadius, out double fraction))
            {
                groundSmokeBudget = 0;
                return;
            }
            var impact = localPosition + (end - localPosition) * fraction;
            var normal = impact / impact.Magnitude;
            var surface = normal * groundRadius;
            groundSmokeNormal = new Vector3((float)-normal.Y, (float)normal.X, 0);
            var tangent = new Vector3(groundSmokeNormal.y, -groundSmokeNormal.x, 0);
            var surfaceVelocity = ToView(CollisionManager.SurfaceVelocity(earth, surface) - earth.Velocity);
            var point = ToRenderPosition(surface) + new Vector3(0, 0, -.3f);
            groundSmokeBudget = Math.Min(120, groundSmokeBudget + seconds * (50 + 100 * throttle));
            int count = (int)groundSmokeBudget;
            groundSmokeBudget -= count;
            for (int i = 0; i < count; i++)
            {
                var p = new ParticleSystem.EmitParams();
                p.position = point + groundSmokeNormal * (2f * (float)UnitsPerMeter);
                p.velocity = surfaceVelocity + tangent * (UnityEngine.Random.Range(-22f, 22f) * (float)UnitsPerMeter)
                    + groundSmokeNormal * (UnityEngine.Random.Range(1f, 5f) * (float)UnitsPerMeter);
                groundSmokeParticles.Emit(p, 1);
            }
        }
        private void ResolveGroundSmoke(CelestialBody earth, double seconds)
        {
            if (seconds <= 0 || groundSmokeParticles == null) return;
            int count = groundSmokeParticles.GetParticles(groundSmokeBuffer);
            float radius = (float)((earth.RadiusMeters + Terrain.Height(earth, rocket.Position - earth.Position) + 1) * UnitsPerMeter);
            float damping = Mathf.Exp(-1.5f * (float)seconds);
            for (int i = 0; i < count; i++)
            {
                var particle = groundSmokeBuffer[i];
                var radial = new Vector3(particle.position.x + renderOrigin.x, particle.position.y + renderOrigin.y, 0);
                if (radial.sqrMagnitude >= radius * radius || radial.sqrMagnitude == 0) continue;
                var normal = radial.normalized;
                particle.position = new Vector3(normal.x * radius - renderOrigin.x, normal.y * radius - renderOrigin.y, particle.position.z);
                var physicalRelative = new DoubleVector2(normal.y, -normal.x) * earth.RadiusMeters;
                var surfaceVelocity = ToView(CollisionManager.SurfaceVelocity(earth, physicalRelative) - earth.Velocity);
                var relativeVelocity = particle.velocity - surfaceVelocity;
                float inward = Vector3.Dot(relativeVelocity, normal);
                if (inward < 0) relativeVelocity -= normal * inward;
                particle.velocity = surfaceVelocity + relativeVelocity * damping;
                groundSmokeBuffer[i] = particle;
            }
            groundSmokeParticles.SetParticles(groundSmokeBuffer, count);
        }
        // Smoke rolls off both edges of the whole flame: small puffs at the nozzle, large ones at the end.
        private void EmitSmoke(ref double budget, Vector3 position, Vector3 airVelocity, Vector2 backward, float plumeScale, float half, float length)
        {
            int count = Math.Min((int)budget, 180); budget -= count; var sideways = new Vector2(-backward.y, backward.x); float meter = (float)UnitsPerMeter;
            for (int i = 0; i < count; i++)
            {
                float along = UnityEngine.Random.value, side = UnityEngine.Random.value < .5f ? -1 : 1, size = UnityEngine.Random.Range(5f, 11f) * plumeScale * Mathf.Lerp(.35f, 1, along);
                // Near the end of the flame the puffs close in behind it.
                float beside = side * (half + size * .3f) * (along < .8f ? 1 : UnityEngine.Random.value);
                smokeParticles.Emit(new ParticleSystem.EmitParams
                {
                    position = position + (Vector3)(backward * (along * length) + sideways * beside) * meter,
                    velocity = airVelocity + (Vector3)(backward + sideways * (side * UnityEngine.Random.Range(.3f, 1f))) * (UnityEngine.Random.Range(.3f, 1f) * plumeScale * meter),
                    startSize = size * meter
                }, 1);
            }
        }
        private void AdvanceVisualParticles(ParticleSystem particles, double seconds, Vector3 gravity)
        {
            if (particles == null) return;
            var force = particles.forceOverLifetime; force.x = gravity.x; force.y = gravity.y; force.z = 0;
            particles.GetComponent<ParticleSystemRenderer>().enabled = !showMap;
            double maxAdvance = particles == smokeParticles ? 240 : 5;
            if (seconds > maxAdvance) particles.Clear();
            else if (seconds > 0) particles.Simulate((float)seconds, false, false, false);
        }
        // Hot core, shock diamonds and a translucent turbulent exhaust envelope.
        private static Sprite CreateEngineFlameSprite()
        {
            const int w = 256, h = 512;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float p = 1f - (y + .5f) / h;
                float nx = Mathf.Abs((x + .5f) / w * 2f - 1f);
                float turbulence = Mathf.PerlinNoise(x * .045f + 4f, y * .065f + 8f);
                float width = (.24f + .44f * Mathf.Sqrt(p)) * Mathf.Pow(1f - p, .58f);
                width *= .88f + .24f * turbulence;
                float edge = Mathf.SmoothStep(0, 1, Mathf.Clamp01((width - nx) / .08f));
                float diamonds = .6f + .4f * Mathf.Cos(p * 48f);
                float coreWidth = width * (.27f + .18f * diamonds);
                float core = Mathf.Clamp01((coreWidth - nx) / Mathf.Max(.025f, coreWidth * .4f));
                float fade = Mathf.Pow(1f - p, .55f) * Mathf.SmoothStep(0f, .035f, 1f - p);
                float alpha = edge * fade * (.55f + .45f * turbulence);
                var c = Color.Lerp(new Color(1f, .19f, .025f), new Color(1f, .75f, .25f), Mathf.Clamp01(1f - p * 1.3f));
                c = Color.Lerp(c, new Color(.82f, .91f, 1f), core * Mathf.Clamp01(1f - p * 1.15f));
                c.a = Mathf.Clamp01(alpha + core * fade * .4f);
                pixels[y * w + x] = c;
            }
            texture.SetPixels(pixels); texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, 1f), h);
        }
        // Near a surface, such as on the moon, the ground stays at the bottom of the screen.
        private void KeepViewUpright(DoubleVector2 origin, float interpolationAlpha)
        {
            const double nearSurfaceMeters = 100000;
            for (int i = 0; i < system.Bodies.Count; i++)
            {
                var body = InterpolateBodyPosition(i, interpolationAlpha) - origin;
                double upX = renderOriginX + body.Y * UnitsPerMeter, upY = renderOriginY - body.X * UnitsPerMeter;
                if (Math.Sqrt(upX * upX + upY * upY) / UnitsPerMeter - system.Bodies[i].RadiusMeters > nearSurfaceMeters) continue;
                float upright = (float)(Math.Atan2(-upX, upY) * 180 / Math.PI);
                cameraRotationDegrees = Mathf.MoveTowardsAngle(cameraRotationDegrees, upright, 90 * Time.unscaledDeltaTime);
                return;
            }
        }
        private void HandleCameraInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
                float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
                if (x != 0 || y != 0) { if (showMap) mapFollowRocket = false; else followRocket = false; }
                Vector3 movement = Quaternion.Euler(0, 0, showMap ? 0 : cameraRotationDegrees) * new Vector3(x, y, 0).normalized;
                cameraOffset += new Vector2(movement.x, movement.y) * (cameraZoom * 1.5f * Time.unscaledDeltaTime);
                float z = (keyboard.minusKey.isPressed || keyboard.numpadMinusKey.isPressed ? 1 : 0) - (keyboard.equalsKey.isPressed || keyboard.numpadPlusKey.isPressed ? 1 : 0);
                cameraZoom = Mathf.Clamp(cameraZoom * Mathf.Exp(z * Time.unscaledDeltaTime), MinZoom, MaxZoom);
            }
            HandleCameraTouches();
            var mouse = Mouse.current;
            if (mouse == null) return;
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0) cameraZoom = Mathf.Clamp(cameraZoom * Mathf.Exp(-Mathf.Sign(wheel) * (Mathf.Abs(wheel) <= 1f ? Mathf.Abs(wheel) : Mathf.Min(Mathf.Abs(wheel) / 120f, 4f)) * 0.5f), MinZoom, MaxZoom);
            if (mouse.middleButton.isPressed || mouse.rightButton.isPressed) {
                var delta = mouse.delta.ReadValue(); if (delta.sqrMagnitude > 0) { if (showMap) mapFollowRocket = false; else followRocket = false; }
                PanCamera(delta);
            }
        }
        // Moves the view along with the pointer, in pixels.
        private void PanCamera(Vector2 pixels)
        {
            Vector3 delta = Quaternion.Euler(0, 0, showMap ? 0 : cameraRotationDegrees) * new Vector3(pixels.x, pixels.y, 0);
            cameraOffset -= new Vector2(delta.x, delta.y) * (2f * cameraZoom / Mathf.Max(1, view.pixelHeight));
        }
        private static Vector3 ToView(DoubleVector2 p) => new Vector3((float)(-p.Y * UnitsPerMeter), (float)(p.X * UnitsPerMeter), 0);
        private Vector3 ToRenderPosition(DoubleVector2 p) => new Vector3(
            (float)(-p.Y * UnitsPerMeter - renderOriginX), (float)(p.X * UnitsPerMeter - renderOriginY), 0);
        private void ShiftWorldParticles(ParticleSystem particles, Vector2 shift)
        {
            // Vector2's approximate equality treats metre-scale shifts as zero
            // at this project's 1e-8 units-per-metre scale.
            if (particles == null || (shift.x == 0f && shift.y == 0f)) return;
            int count = particles.GetParticles(shiftedParticleBuffer);
            for (int i = 0; i < count; i++)
                shiftedParticleBuffer[i].position -= new Vector3(shift.x, shift.y, 0);
            particles.SetParticles(shiftedParticleBuffer, count);
        }
        private void ApplyCheats()
        {
            if (rocket == null || system == null) return;
            system.TestGravityEnabled = !cheatNoGravity;
            rocket.NoDrag = cheatNoDrag;
            rocket.InfiniteFuel = cheatInfiniteFuel;
            rocket.NoDamage = cheatNoDamage;
            nextPredictionTime = 0;
        }
        private void StartDesignedFlight()
        {
            activeDifficulty = selectedDifficulty;
            activeDesign = savedDesign;
            PlayerPrefs.SetInt("RocketDifficulty", (int)selectedDifficulty);
            PlayerPrefs.Save();
            ResetSimulationState();
            flightStarted = true; showMainMenu = false;
        }
        private void DrawPredictedPath()
        {
            var oldColor = GUI.color;
            GUI.color = new Color(.3f, .85f, 1f, .9f);
            if (showRocketPath) { if (rocketPrediction != null && !DrawOrbit(rocket.Position, rocket.Velocity)) DrawDashedPath(predictedPath); DrawImpact(rocketPrediction); }
            for (int i = 0; i < detachedPredictedPaths.Count; i++)
            {
                if (hiddenStagePaths.ContainsKey(i) && hiddenStagePaths[i]) continue;
                GUI.color = Color.HSVToRGB(Mathf.Repeat(.08f + i * .24f, 1f), .7f, 1f);
                if (stagePredictions[i] != null && !DrawOrbit(system.DetachedStages[i].Position, system.DetachedStages[i].Velocity)) DrawDashedPath(detachedPredictedPaths[i]);
                DrawImpact(stagePredictions[i]);
            }
            if (navigateToMoon && lunarPlan != null && lunarPlan.Ready && lunarPlan.NumericallyVerified)
            {
                GUI.color = new Color(.4f, 1f, .35f, .85f);
                DrawTrajectory(lunarPlan.Path);
                DrawLunarMarker(lunarPlan.BurnPoint, "Vertrekpunt");
                DrawLunarDirection(lunarPlan.BurnPoint, lunarPlan.BurnDirection);
                DrawLunarMarker(lunarPlan.ArrivalPoint, "Berekende maanpassage");
            }
            GUI.color = oldColor;
        }
        private void DrawImpact(OrbitPrediction prediction)
        {
            if (prediction == null || prediction.ImpactBody == null) return;
            var p = view.WorldToScreenPoint(ToRenderPosition(prediction.ImpactPosition));
            if (p.z <= 0 || p.x < 0 || p.x > Screen.width || p.y < 0 || p.y > Screen.height) return;
            float x = p.x, y = Screen.height - p.y;
            GUI.DrawTexture(new Rect(x - 5, y - 1, 10, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1, y - 5, 2, 10), Texture2D.whiteTexture);
            GUI.Label(new Rect(x + 7, y, 250, 22), $"Inslag {prediction.ImpactBody}: {prediction.ImpactSeconds:F0} s");
        }
        private void DrawLunarMarker(DoubleVector2 point, string label)
        {
            var screen = view.WorldToScreenPoint(ToRenderPosition(point));
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return;
            float x = screen.x, y = Screen.height - screen.y;
            GUI.DrawTexture(new Rect(x - 4, y - 4, 8, 8), Texture2D.whiteTexture);
            GUI.Label(new Rect(x + 8, y - 18, 220, 22), label);
        }
        private void DrawLunarDirection(DoubleVector2 point, DoubleVector2 direction)
        {
            var screen = view.WorldToScreenPoint(ToRenderPosition(point));
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return;
            var viewDirection = view.transform.InverseTransformDirection(new Vector3((float)-direction.Y, (float)direction.X, 0));
            var guiDirection = new Vector2(viewDirection.x, -viewDirection.y).normalized;
            var p = new Vector2(screen.x, Screen.height - screen.y) + guiDirection * 23;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(guiDirection.x, -guiDirection.y) * Mathf.Rad2Deg, p);
            GUI.DrawTexture(new Rect(p.x - 7, p.y - 7, 14, 14), rocketMarker);
            GUI.matrix = matrix;
        }
        private void DrawElementMarker(DoubleVector2 position, double seconds, string label)
        {
            double angle = -system.Bodies[1].RotationRateRadiansPerSecond * seconds;
            var p = new DoubleVector2(position.X * Math.Cos(angle) - position.Y * Math.Sin(angle), position.X * Math.Sin(angle) + position.Y * Math.Cos(angle));
            var screen = view.WorldToScreenPoint(ToRenderPosition(p));
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return;
            float x = screen.x, y = Screen.height - screen.y;
            GUI.DrawTexture(new Rect(x - 3, y - 3, 6, 6), Texture2D.whiteTexture);
            GUI.Label(new Rect(x + 5, y - 18, 180, 22), $"{label} (osculerend)");
        }
        private void DrawTrajectory(List<DoubleVector2> path)
        {
            var color = GUI.color;
            // A soft halo with a bright center keeps the trajectory readable at any zoom.
            for (int pass = 0; pass < 2; pass++)
            {
                GUI.color = pass == 0 ? new Color(color.r, color.g, color.b, color.a * .22f) : color;
                float width = pass == 0 ? 5f : 2f;
                for (int i = 1; i < path.Count; i++)
                {
                    var a = view.WorldToScreenPoint(ToRenderPosition(path[i - 1]));
                    var b = view.WorldToScreenPoint(ToRenderPosition(path[i]));
                    if (a.z <= 0 || b.z <= 0) continue;
                    DrawGuiLine(new Vector2(a.x, Screen.height - a.y), new Vector2(b.x, Screen.height - b.y), width);
                }
            }
            GUI.color = color;
        }
        private void DrawOrbitExtrema(List<DoubleVector2> path)
        {
            if (path.Count < 3) return;
            for (int i = 1; i < path.Count - 1; i++)
            {
                double previous = path[i - 1].Magnitude, current = path[i].Magnitude, next = path[i + 1].Magnitude;
                bool apogee = current > previous && current >= next;
                bool perigee = current < previous && current <= next;
                if (!apogee && !perigee) continue;
                var screen = view.WorldToScreenPoint(ToRenderPosition(path[i]));
                if (screen.z <= 0 || screen.x < 0 || screen.x >= Screen.width || screen.y < 0 || screen.y >= Screen.height) continue;
                float x = screen.x, y = Screen.height - screen.y;
                GUI.DrawTexture(new Rect(x - 3, y - 3, 6, 6), Texture2D.whiteTexture);
                double altitudeKm = (current - system.Bodies[1].RadiusMeters) / 1000;
                GUI.Label(new Rect(x + 7, y - 20, 150, 22), $"{(apogee ? "Ap" : "Pe")} {altitudeKm:F0} km");
            }
        }
        private static void DrawGuiLine(Vector2 a, Vector2 b, float width)
        {
            Vector2 delta = b - a;
            if (delta.sqrMagnitude < .01f) return;
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * .5f, delta.magnitude, width), Texture2D.whiteTexture);
            GUI.matrix = old;
        }
        private void DrawVelocityArrow()
        {
            var earth = system.Bodies[1];
            var relativePosition = rocket.Position - earth.Position;
            var velocity = rocket.Velocity - CollisionManager.SurfaceVelocity(earth, relativePosition);
            double speed = velocity.Magnitude;
            if (rocket.State == ContactState.Crashed || rocket.State == ContactState.BurnedUp) return;
            if (speed >= .1)
            {
                // Normalize in metres per second before converting to view space;
                // render units are too small for Unity's Vector2.normalized threshold.
                var worldDirection = new Vector3((float)(-velocity.Y / speed), (float)(velocity.X / speed), 0);
                var cameraDirection = view.transform.InverseTransformDirection(worldDirection);
                lastVelocityArrowDirection = new Vector2(cameraDirection.x, -cameraDirection.y).normalized;
            }
            var direction = lastVelocityArrowDirection;
            float halfWidth = Mathf.Max(30, Screen.width * .5f - 45);
            float halfHeight = Mathf.Max(30, Screen.height * .5f - 45);
            float distance = Mathf.Min(halfWidth / Mathf.Max(.0001f, Mathf.Abs(direction.x)), halfHeight / Mathf.Max(.0001f, Mathf.Abs(direction.y)));
            var point = new Vector2(Screen.width * .5f, Screen.height * .5f) + direction * distance;
            var old = GUI.matrix;
            GUI.color = Color.white;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg, point);
            GUI.DrawTexture(new Rect(point.x - 12, point.y - 12, 24, 24), rocketMarker);
            GUI.matrix = old;
            float labelX = Mathf.Clamp(point.x - 38, 5, Screen.width - 80);
            float labelY = Mathf.Clamp(point.y + 13, 5, Screen.height - 25);
            GUI.Label(new Rect(labelX, labelY, 80, 22), $"{speed:F1} m/s");
        }
        private void DrawMapMarkers()
        {
            for (int i = 0; i < visuals.Length + 2; i++)
            {
                bool launch = i == visuals.Length; bool isRocket = i == visuals.Length + 1;
                Vector3 point = launch ? launchTower.position : isRocket ? ToRenderPosition(renderedRocketPosition - renderedEarthPosition) : visuals[i].position;
                Vector3 p = view.WorldToScreenPoint(point);
                if (p.z <= 0 || p.x < 0 || p.x >= Screen.width || p.y < 0 || p.y >= Screen.height) continue;
                float x = p.x, y = Screen.height - p.y;
                // GUI coordinates are pixels, so marker and text remain the same size while zooming.
                GUI.color = new Color(.75f, .9f, 1f);
                if (isRocket)
                {
                    var oldMatrix = GUI.matrix;
                    GUI.color = Color.white;
                    GUIUtility.RotateAroundPivot(-InterpolateRocketOrientation((float)clock.InterpolationAlpha) * Mathf.Rad2Deg, new Vector2(x, y));
                    GUI.DrawTexture(new Rect(x - 8, y - 8, 16, 16), rocketMarker);
                    GUI.matrix = oldMatrix;
                }
                else
                {
                    GUI.DrawTexture(new Rect(x - 5, y - 1, 10, 2), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(x - 1, y - 5, 2, 10), Texture2D.whiteTexture);
                }
                GUI.Label(new Rect(x + 8, y - 22, 100, 22), (launch ? "Lanceertoren" : isRocket ? "Raket" : system.Bodies[i].Name));
                GUI.color = Color.white;
            }
            for (int i = 0; i < system.DetachedStages.Count; i++)
            {
                var stage = system.DetachedStages[i];
                if (stage.State == ContactState.Crashed || stage.State == ContactState.BurnedUp) continue;
                var point = ToRenderPosition(InterpolateDetachedPosition(i, (float)clock.InterpolationAlpha) - renderedEarthPosition);
                var screen = view.WorldToScreenPoint(point);
                if (screen.z <= 0 || screen.x < 0 || screen.x >= Screen.width || screen.y < 0 || screen.y >= Screen.height) continue;
                var center = new Vector2(screen.x, Screen.height - screen.y);
                var oldMatrix = GUI.matrix;
                GUI.color = Color.white;
                GUIUtility.RotateAroundPivot(-(float)stage.OrientationRadians * Mathf.Rad2Deg, center);
                GUI.DrawTexture(new Rect(center.x - 7, center.y - 7, 14, 14), rocketMarker);
                GUI.matrix = oldMatrix;
                GUI.Label(new Rect(center.x + 8, center.y - 22, 100, 22), $"Trap {i + 1}");
                if (GUI.Button(new Rect(center.x - 12, center.y - 12, 24, 24), GUIContent.none, GUIStyle.none))
                { mapFollowStage = i; selectedStage = i; mapFollowRocket = true; followRocket = true; }
            }
        }
        private void ToggleMap()
        {
            if (!showMap) {
                savedCameraOffset = cameraOffset; savedCameraZoom = cameraZoom;
                if (!mapVisited)
                {
                    mapCameraOffset = ToView(renderedRocketPosition - renderedEarthPosition);
                    mapCameraZoom = .15f; mapVisited = true;
                }
                mapFollowRocket = true;
                mapFollowStage = -1;
                nextPredictionTime = 0;
                predictedPath.Clear();
                detachedPredictedPaths.Clear();
                cameraOffset = ToView(renderedRocketPosition - renderedEarthPosition); cameraZoom = mapCameraZoom; showMap = true;
            } else {
                mapCameraOffset = cameraOffset; mapCameraZoom = cameraZoom;
                cameraOffset = savedCameraOffset; cameraZoom = savedCameraZoom; showMap = false;
            }
        }
        private Camera CreateCamera() { var go = new GameObject("Main Camera"); go.tag = "MainCamera"; return go.AddComponent<Camera>(); }
        private static Transform CreateStarField()
        {
            var go = new GameObject("Sterrenachtergrond");
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 }; mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(Shader.Find("Sprites/Default"));
            material.mainTexture = Resources.Load<Texture2D>("StarBackground");
            go.AddComponent<MeshRenderer>().material = material;
            return go.transform;
        }

        private static Mesh CreateCircleMesh()
        {
            const int segments = 4096;
            var vertices = new Vector3[segments + 1]; var uv = new Vector2[segments + 1]; var triangles = new int[segments * 3];
            uv[0] = new Vector2(.5f, .5f);
            for (int i = 0; i < segments; i++) {
                double angle = 2 * Math.PI * i / segments;
                float x = (float)(.5 * Math.Cos(angle)), y = (float)(.5 * Math.Sin(angle));
                vertices[i + 1] = new Vector3(x, y, 0); uv[i + 1] = new Vector2(x + .5f, y + .5f);
                triangles[i * 3] = 0; triangles[i * 3 + 1] = (i + 1) % segments + 1; triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh(); mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles; mesh.RecalculateBounds(); return mesh;
        }
        // A 100 km visual atmosphere. This does not yet model air or drag.
        private static Mesh CreateAtmosphereMesh()
        {
            const int segments = 4096;
            var vertices = new Vector3[segments * 2];
            var colors = new Color[vertices.Length];
            var triangles = new int[segments * 6];
            float outerRadius = .5f * (1f + 100000f / 6371000f);
            for (int i = 0; i < segments; i++)
            {
                double angle = 2 * Math.PI * i / segments;
                float x = (float)Math.Cos(angle), y = (float)Math.Sin(angle);
                vertices[i * 2] = new Vector3(x * .5f, y * .5f, 0);
                vertices[i * 2 + 1] = new Vector3(x * outerRadius, y * outerRadius, 0);
                colors[i * 2] = new Color(.25f, .65f, 1f, .38f);
                colors[i * 2 + 1] = new Color(.08f, .22f, .4f, 0f);
                int next = (i + 1) % segments;
                int t = i * 6;
                triangles[t] = i * 2; triangles[t + 1] = next * 2 + 1; triangles[t + 2] = i * 2 + 1;
                triangles[t + 3] = i * 2; triangles[t + 4] = next * 2; triangles[t + 5] = next * 2 + 1;
            }
            var mesh = new Mesh(); mesh.vertices = vertices; mesh.colors = colors; mesh.triangles = triangles; mesh.RecalculateBounds(); return mesh;
        }
        // Flat rays and halos around the sun, twice as wide as the sun itself.
        private static Transform CreateSunGlow()
        {
            var mesh = new ShapeMesh("Zonnegloed");
            const int points = 96;
            for (int layer = 0; layer < 4; layer++)
            {
                float size = .98f - .13f * layer; var color = new Color(1, .42f + .11f * layer, .08f + .05f * layer, .13f + .07f * layer);
                int center = mesh.Vertex(0, 0, color);
                for (int i = 0; i < points; i++)
                {
                    float angle = i * 2 * Mathf.PI / points, wave = 1 + .07f * Mathf.Sin(angle * 11 + layer) + .05f * Mathf.Sin(angle * 23 + layer * 2);
                    mesh.Vertex(Mathf.Cos(angle) * size * wave, Mathf.Sin(angle) * size * wave, color);
                }
                for (int i = 0; i < points; i++) mesh.Triangle(center, center + 1 + i, center + 1 + (i + 1) % points);
            }
            mesh.Apply();
            return mesh.Transform;
        }
    }
}















