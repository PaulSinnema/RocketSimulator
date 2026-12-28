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
        private bool showMainMenu = true, flightStarted, launchWarningOpen;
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
        private Transform rocketVisual, flame, parachuteVisual;
        private LegsView legs;
        private static Sprite jetSprite;
        private readonly List<(GameObject Visual, Vector2 Direction, float Height)> thrusterJets = new List<(GameObject, Vector2, float)>();
        private ShapeMesh reentryFlame;
        private ParticleSystem exhaustParticles, smokeParticles, groundSmokeParticles, explosionFireParticles, explosionSmokeParticles, explosionDebrisParticles;
        private AudioSource musicAudio;
        private GameSounds sounds;
        private readonly ParticleSystem.Particle[] groundSmokeBuffer = new ParticleSystem.Particle[1800];
        private readonly ParticleSystem.Particle[] flameCollisionBuffer = new ParticleSystem.Particle[1800];
        private Vector3 groundSmokeNormal = Vector3.up;
        private readonly List<(Vector2 Place, float Scale)> nozzles = new List<(Vector2, float)>();
        private double exhaustParticleBudget, smokeParticleBudget, groundSmokeBudget;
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
            parachuteVisual = ParachuteView.Create();
            rocketMarker = CreateRocketMarker();
            exhaustParticles = CreateExhaustParticles(false);
            smokeParticles = CreateExhaustParticles(true);
            // Keep the visual plume aligned with the nozzle as the rocket turns.
            var exhaustMain = exhaustParticles.main;
            exhaustMain.simulationSpace = ParticleSystemSimulationSpace.Local;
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
            smokeGradient.SetKeys(new[] { new GradientColorKey(new Color(.65f, .62f, .58f), 0),
                new GradientColorKey(new Color(.32f, .34f, .37f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.55f, .002f),
                    new GradientAlphaKey(.45f, .7f), new GradientAlphaKey(0, 1) });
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
            detachedReentryVisuals.Clear(); detachedVisuals.Clear(); detachedNames.Clear(); explodedStages.Clear(); previousDetachedPositions.Clear(); currentDetachedPositions.Clear(); previousDetachedOrientations.Clear(); currentDetachedOrientations.Clear(); selectedStage = -1;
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
            rocket.ConfigureTopParts(activeDesign.Top.Thrusters, activeDesign.Top.Has(PartKind.Legs));
            ApplyCheats();
            rocket.SafeLandingSpeedMetersPerSecond = difficulty.SafeLandingSpeed;
            rocket.BurnUpHeatLoad = difficulty.HeatLimit;
            if (rocketVisual != null)
            {
                Destroy(rocketVisual.gameObject);
                rocketVisual = CreateRocketVisual(rocket.Stages.Count, out flame);
            }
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
            speedIndex = 1;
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
            if (exhaustParticles != null) exhaustParticles.Clear();
            if (smokeParticles != null) smokeParticles.Clear();
            if (groundSmokeParticles != null) groundSmokeParticles.Clear();
            if (explosionFireParticles != null) explosionFireParticles.Clear();
            if (explosionDebrisParticles != null) explosionDebrisParticles.Clear();
            if (explosionSmokeParticles != null) explosionSmokeParticles.Clear();
            sounds?.StopAll();
            ground?.Clear(); wetStages.Clear(); rocketWasInWater = false;
            exhaustParticleBudget = smokeParticleBudget = groundSmokeBudget = 0;
            renderedParticleTime = lastParticleTime = 0;
            renderOrigin = Vector2.zero;
            renderOriginX = renderOriginY = 0;
            cameraZoom = StartZoom;
            cameraOffset = new Vector2(0, (float)(system.Bodies[1].RadiusMeters * UnitsPerMeter));
        }
        private void Update()
        {
            if (rocket == null) return;
            if (!showMainMenu) HandleRocketInput();
            if (!showMainMenu && navigateToMoon && !lunarPlanLocked && lunarPlan != null && lunarPlan.NumericallyVerified &&
                clock.SimulationTimeSeconds > lunarBurnStartTime + 15)
            { lunarPlan = null; lunarGeneration++; lunarTask = null; nextLunarCompute = 0; }
            if (!showMainMenu && navigateToMoon && !lunarPlanLocked && lunarPlan != null && lunarPlan.Ready && lunarPlan.EnoughFuel &&
                rocket.CurrentThrust > 0 && Math.Abs(lunarBurnStartTime - clock.SimulationTimeSeconds) <= 30)
            { lunarPlanLocked = true; lunarBurnDeltaV = 0; }
            if ((rocket.EnginesOn || rocket.ParachuteDeployed) && simulationSpeed > 3) SetSpeedIndex(3);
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
            }, () => !(rocket.ParachuteDeployed && simulationSpeed > 3));
            if (rocket.ParachuteDeployed && simulationSpeed > 3) SetSpeedIndex(3);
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
            var controlKeys = Keyboard.current;
            bool jetsEnabled = rocket.CanSteerCapsule && HasCapsule && controlKeys != null && !showMap;
            if (leftJet != null) leftJet.gameObject.SetActive(jetsEnabled && controlKeys.qKey.isPressed);
            if (rightJet != null) rightJet.gameObject.SetActive(jetsEnabled && controlKeys.eKey.isPressed);
            bool turning = HasCapsule && controlKeys != null;
            UpdateThrusterJets(turning ? (controlKeys.eKey.isPressed ? 1 : 0) - (controlKeys.qKey.isPressed ? 1 : 0) : 0);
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
            var keys = Keyboard.current;
            bool active = !showMainMenu && simulationSpeed > 0;
            bool turning = keys != null && (keys.qKey.isPressed || keys.eKey.isPressed) && HasCapsule && rocket.State == ContactState.Flying;
            bool steering = rocket.ThrustersFiring || turning && (rocket.CanSteerCapsule || rocket.TurnFactor > 1);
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
        private void SetSpeedIndex(int requested)
        {
            int limit = rocket.EnginesOn || rocket.ParachuteDeployed ? 3 : speeds.Length - 1;
            int selected = Mathf.Clamp(requested, 0, limit);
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
                    float halfWidth = i == 0 && rocket.Boosters != null ? 7.4f : stage.Fins > 0 ? 3f : 2.4f;
                    AppendPlasmaContour(leftEdge, rightEdge, new float[] { -halfWidth, halfWidth, -2.4f, 2.4f, -2.4f, 2.4f }, y, height);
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
            // The lines start at the parachute part, wherever it sits in the rocket.
            var pack = new DoubleVector2(Math.Cos(orientation), Math.Sin(orientation)) * activeDesign.ParachuteTop;
            parachuteVisual.position = ToRenderPosition(position + pack - origin) + new Vector3(0, 0, -.32f);
            parachuteVisual.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg);
            float inflation = Mathf.Max(.05f, (float)rocket.ParachuteInflation);
            parachuteVisual.localScale = new Vector3((float)UnitsPerMeter * inflation, (float)UnitsPerMeter, 1);
            parachuteVisual.gameObject.SetActive(!showMap && rocket.ParachuteDeployed && rocket.State == ContactState.Flying);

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
            if (keys == null) return;
            if (keys.spaceKey.wasPressedThisFrame) ToggleEngine();
            if (keys.fKey.wasPressedThisFrame) followRocket = !followRocket;
            if (keys.xKey.wasPressedThisFrame) SeparateStage();
            float right = 0, forward = 0;
            if (HasCapsule && rocket.State == ContactState.Flying)
            {
                right = (keys.lKey.isPressed ? 1 : 0) - (keys.jKey.isPressed ? 1 : 0); forward = (keys.uKey.isPressed ? 1 : 0) - (keys.oKey.isPressed ? 1 : 0);
            }
            rocket.PushRight = right; rocket.PushForward = forward;
            if (keys.gKey.wasPressedThisFrame) ToggleLegs();
            if (rocket.State == ContactState.BurnedUp) return;
            double direction = (keys.eKey.isPressed ? 1 : 0) - (keys.qKey.isPressed ? 1 : 0);
            // Steering takes a capsule; engine and separation also work without one.
            if (HasCapsule) rocket.TryRotate(-direction * 0.5 * rocket.TurnFactor * Time.unscaledDeltaTime);
            double throttle = (keys.iKey.isPressed ? 1 : 0) - (keys.kKey.isPressed ? 1 : 0);
            rocket.Engine.Throttle += throttle * 0.35 * Time.unscaledDeltaTime;
        }
        private void ToggleLegs()
        {
            if (rocket.ToggleLegs()) sounds.Play(Sound.PartSnap, .8f);
        }
        // Side boosters go first, then the lowest stage.
        private void SeparateStage()
        {
            double throttle = rocket.Engine.Throttle;
            var section = LowestSection; var boosters = rocket.SeparateBoosters(3);
            if (boosters != null)
            {
                foreach (var booster in boosters)
                    AddDetached(booster, "Booster", root => RocketPartPainter.AddBooster(root, section.Booster, 0, -(float)section.Booster.Bottom));
            }
            else
            {
                if (!activeDesign.CanSeparate(CurrentStage)) return;
                string name = "Trap " + (CurrentStage + 1);
                var detached = rocket.SeparateStage(2.0, section.Height);
                if (detached == null) return;
                AddDetached(detached, name, root =>
                {
                    RocketPartPainter.AddSprites(root, section, 0);
                    var legs = new LegsView(root); legs.Add(section, 0); legs.Update(false, 0);
                });
                rocket.Engine.Throttle = throttle;
                previousRocketPosition = currentRocketPosition = rocket.Position;
            }
            sounds.Play(Sound.StageSeparation, .9f);
            nextPredictionTime = 0;
            Destroy(rocketVisual.gameObject);
            rocketVisual = CreateRocketVisual(rocket.Stages.Count, out flame);
        }
        private void AddDetached(DetachedStage detached, string name, Action<Transform> draw)
        {
            previousDetachedPositions.Add(detached.Position); currentDetachedPositions.Add(detached.Position); previousDetachedOrientations.Add(detached.OrientationRadians); currentDetachedOrientations.Add(detached.OrientationRadians);
            var root = new GameObject(name + " (afgestoten)").transform;
            root.localScale = Vector3.one * (float)UnitsPerMeter;
            draw(root);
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
            legs = new LegsView(root); thrusterJets.Clear();
            for (int i = 0; i < stageCount; i++)
            {
                var stage = activeDesign.Stages[activeDesign.Stages.Count - stageCount + i];
                RocketPartPainter.AddSprites(root, stage, y);
                legs.Add(stage, y);
                if (stage.Booster != null && rocket.Stages[i].Boosters != null)
                    foreach (int side in new[] { -1, 1 }) RocketPartPainter.AddBooster(root, stage.Booster, side * (float)RocketLayout.SideOffset, y);
                AddThrusterJets(root, stage, y);
                y += (float)stage.Height;
            }
            RocketPartPainter.AddSprites(root, activeDesign.Top, y); legs.Add(activeDesign.Top, y); AddThrusterJets(root, activeDesign.Top, y); legs.Update(false, 0);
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
        // Three small jets on each side of every pair of thrusters.
        private void AddThrusterJets(Transform root, RocketSection section, float bottom)
        {
            foreach (var part in section.Parts)
            {
                if (part.Kind != PartKind.Thruster) continue;
                float y = bottom + (float)(part.Bottom + part.Height / 2);
                foreach (int side in new[] { -1, 1 })
                {
                    AddJet(root, new Vector2(side * 2.32f, y + .6f), new Vector2(0, 1), 0); AddJet(root, new Vector2(side * 2.32f, y - .6f), new Vector2(0, -1), 0);
                    AddJet(root, new Vector2(side * 2.85f, y), new Vector2(side, 0), y);
                }
            }
        }
        private void AddJet(Transform root, Vector2 place, Vector2 direction, float height)
        {
            if (jetSprite == null) jetSprite = CreateEngineFlameSprite();
            var jet = new GameObject("Stuurraketje").transform; jet.SetParent(root, false);
            jet.localPosition = new Vector3(place.x, place.y, 0); jet.localScale = new Vector3(1.1f, 2.6f, 1);
            // The flame picture points down.
            jet.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90);
            var renderer = jet.gameObject.AddComponent<SpriteRenderer>(); renderer.sprite = jetSprite; renderer.color = new Color(.85f, .93f, 1, .9f); renderer.sortingOrder = 3;
            jet.gameObject.SetActive(false);
            thrusterJets.Add((jet.gameObject, direction, height));
        }
        // A jet burns against the push, and at the top or bottom to turn.
        private void UpdateThrusterJets(int turn)
        {
            bool gas = rocket.State == ContactState.Flying && rocket.ThrusterGas > 0 && !showMap; float middle = (float)rocket.LengthMeters / 2;
            foreach (var jet in thrusterJets)
            {
                float push = -(jet.Direction.x * (float)rocket.PushRight + jet.Direction.y * (float)rocket.PushForward);
                bool turns = turn != 0 && jet.Direction.x != 0 && -jet.Direction.x * (jet.Height > middle ? 1 : -1) * turn > 0;
                jet.Visual.SetActive(gas && (push > 0 || turns));
            }
        }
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
                ? new[] { new GradientColorKey(new Color(.65f, .62f, .58f), 0), new GradientColorKey(new Color(.32f, .34f, .37f), 1) }
                : new[] { new GradientColorKey(new Color(1f, .96f, .75f), 0), new GradientColorKey(new Color(1f, .3f, .03f), .45f), new GradientColorKey(new Color(.45f, .06f, .01f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(smoke ? .5f : .9f, .12f), new GradientAlphaKey(0, 1) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float nx = (x + .5f) / 32f - 1, ny = (y + .5f) / 32f - 1;
                float radius = Mathf.Sqrt(nx * nx + ny * ny);
                float noise = Mathf.PerlinNoise(x * .1f + 3, y * .1f + 9);
                float opacity = Mathf.Clamp01((1 - radius) * (smoke ? 2f : 4f)) * (smoke ? .45f + .55f * noise : 1f);
                pixels[y * 64 + x] = new Color(1, 1, 1, opacity);
            }
            texture.SetPixels(pixels); texture.Apply();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Sprites/Default")); renderer.material.mainTexture = texture;
            renderer.sortingOrder = 0;
            // Advance explicitly before emitting new particles so Unity cannot move
            // newborn particles one frame ahead of the interpolated rocket.
            particles.Play(); particles.Pause(); return particles;
        }
        private void UpdateExhaustParticles(DoubleVector2 origin, DoubleVector2 position, float interpolationAlpha)
        {
            if (exhaustParticles == null || smokeParticles == null) return;
            var earth = system.Bodies[1];
            var localPosition = rocket.Position - earth.Position;
            double altitude = localPosition.Magnitude - earth.RadiusMeters;
            bool firing = rocket.CurrentThrust > 0 && rocket.State != ContactState.Crashed && rocket.State != ContactState.BurnedUp;
            renderedParticleTime = clock.SimulationTimeSeconds + .1 * clock.InterpolationAlpha;
            double time = Math.Max(0, renderedParticleTime - lastParticleTime);
            lastParticleTime = renderedParticleTime;
            var gravity = ToView(system.GravityAt(rocket.Position) - system.GravityAt(earth.Position));
            exhaustParticles.transform.SetPositionAndRotation(flame.position, rocketVisual.rotation);
            AdvanceVisualParticles(exhaustParticles, time, Vector3.zero);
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
            // The final (upper) stage uses the smaller engine section of the skin.
            var section = LowestSection; float power = .35f + .65f * Mathf.Sqrt((float)throttle);
            float Scale(int engine) => engine < 0 ? .5f : Mathf.Clamp((float)RocketDesign.Engines[engine].Width / 5.2f, .35f, 1.2f) * (RocketDesign.Engines[engine].Solid ? 1 : power);
            bool boosting = firing && rocket.Boosters != null && rocket.Boosters.Engine.Enabled && (rocket.Boosters.FuelKg > 0 || cheatInfiniteFuel) && section.Booster.Engine >= 0;
            bool mainFiring = firing && rocket.Engine.Enabled && section.Engine >= 0;
            float plumeScale = Mathf.Max(mainFiring ? Scale(section.Engine) : 0, boosting ? Scale(section.Booster.Engine) : 0);
            if (!firing) plumeScale = Scale(section.Engine);
            exhaustParticleBudget = firing ? Math.Min(350, exhaustParticleBudget + time * (450 + 1050 * throttle)) : 0;
            double atmosphere = Math.Max(0, Math.Min(1, Math.Exp(-Math.Max(0, altitude) / 15000)));
            smokeParticleBudget = firing && altitude >= 0 && altitude < 100000
                ? Math.Min(120, smokeParticleBudget + time * (20 + 75 * throttle) * atmosphere) : 0;
            // The rendered rocket defines the nozzle direction, including its rotation.
            // TransformDirection ignores the tiny visual scale used for world units.
            var backward = (Vector2)rocketVisual.TransformDirection(Vector3.down);
            var sideways = (Vector2)rocketVisual.TransformDirection(Vector3.right);
            var vehicleVelocity = ToView(rocket.Velocity - earth.Velocity);
            // Use the same rendered nozzle as the flame, including interpolation and
            // stage changes. Flame follows the nozzle; emitted smoke stays in the world.
            var nozzlePosition = flame.position;
            // Every burning nozzle gets the same number of new particles.
            nozzles.Clear();
            if (mainFiring) nozzles.Add((Vector2.zero, Scale(section.Engine)));
            if (boosting) foreach (int side in new[] { -1, 1 }) nozzles.Add((new Vector2(side * (float)RocketLayout.SideOffset, (float)section.Booster.Bottom), Scale(section.Booster.Engine)));
            double flameBudget = exhaustParticleBudget, smokeBudget = smokeParticleBudget;
            foreach (var nozzle in nozzles)
            {
                exhaustParticleBudget = flameBudget;
                EmitExhaust(exhaustParticles, ref exhaustParticleBudget, nozzlePosition, vehicleVelocity, backward, sideways, false, nozzle.Scale, nozzle.Place);
            }
            ResolveFlamesAtGround(earth, position, origin);
            var airVelocity = ToView(CollisionManager.SurfaceVelocity(earth, localPosition) - earth.Velocity);
            foreach (var nozzle in nozzles)
            {
                smokeParticleBudget = smokeBudget;
                var place = nozzlePosition + (Vector3)(sideways * nozzle.Place.x - backward * nozzle.Place.y) * (float)UnitsPerMeter;
                EmitExhaust(smokeParticles, ref smokeParticleBudget, place, airVelocity, backward, sideways, true, nozzle.Scale);
            }
            EmitGroundSmoke(earth, localPosition, firing, throttle, plumeScale, time);
        }
        private void ResolveFlamesAtGround(CelestialBody earth, DoubleVector2 renderedPosition, DoubleVector2 renderedOrigin)
        {
            var radial = renderedPosition - renderedOrigin;
            double distance = radial.Magnitude;
            double altitude = distance - earth.RadiusMeters - Terrain.Height(earth, radial);
            if (altitude > 150 || distance <= 0) return;
            var normalWorld = new Vector3((float)(-radial.Y / distance), (float)(radial.X / distance), 0);
            var normalLocal = Quaternion.Inverse(exhaustParticles.transform.rotation) * normalWorld;
            var normal = new DoubleVector2(normalLocal.x, normalLocal.y);
            var nozzleOffset = flame.position - rocketVisual.position;
            double nozzleHeight = altitude + Vector3.Dot(nozzleOffset, normalWorld) / UnitsPerMeter;
            int count = exhaustParticles.GetParticles(flameCollisionBuffer);
            bool changed = false;
            for (int i = 0; i < count; i++)
            {
                var particle = flameCollisionBuffer[i];
                var localPosition = new DoubleVector2(particle.position.x / UnitsPerMeter, particle.position.y / UnitsPerMeter);
                var localVelocity = new DoubleVector2(particle.velocity.x / UnitsPerMeter, particle.velocity.y / UnitsPerMeter);
                double radius = Math.Max(.2, particle.GetCurrentSize(exhaustParticles) / UnitsPerMeter * .4);
                if (!CollisionManager.DeflectPlumeFromGround(ref localPosition, ref localVelocity, normal, nozzleHeight, radius, (i & 1) == 0)) continue;
                particle.position = new Vector3((float)(localPosition.X * UnitsPerMeter), (float)(localPosition.Y * UnitsPerMeter), particle.position.z);
                particle.velocity = new Vector3((float)(localVelocity.X * UnitsPerMeter), (float)(localVelocity.Y * UnitsPerMeter), particle.velocity.z);
                flameCollisionBuffer[i] = particle;
                changed = true;
            }
            if (changed) exhaustParticles.SetParticles(flameCollisionBuffer, count);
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
        private void EmitExhaust(ParticleSystem particles, ref double budget, Vector3 position, Vector3 vehicleVelocity,
            Vector2 backward, Vector2 sideways, bool smoke, float plumeScale = 1f, Vector2 place = default)
        {
            int count = Math.Min((int)budget, particles == exhaustParticles ? 350 : particles == smokeParticles ? 180 : 120); budget -= count;
            for (int i = 0; i < count; i++)
            {
                float lateral = UnityEngine.Random.Range(-1f, 1f);
                bool engineFlame = particles == exhaustParticles;
                bool plume = smoke || engineFlame;
                float speed = UnityEngine.Random.Range(smoke ? .3f : plume ? 70f : 90f,
                    smoke ? 1f : plume ? 110f : 180f) * (float)UnitsPerMeter;
                var p = new ParticleSystem.EmitParams();
                if (engineFlame)
                {
                    p.position = new Vector3(place.x + lateral * .65f * plumeScale, place.y, 0) * (float)UnitsPerMeter;
                    p.velocity = Vector3.down * (speed * plumeScale);
                    p.startSize = UnityEngine.Random.Range(2f, 6f) * plumeScale * (float)UnitsPerMeter;
                }
                else
                {
                    p.position = position + new Vector3(sideways.x, sideways.y, 0) * (lateral * (smoke ? 1f : .65f) * plumeScale * (float)UnitsPerMeter);
                    p.velocity = vehicleVelocity + new Vector3(backward.x + sideways.x * lateral * .07f, backward.y + sideways.y * lateral * .07f, 0) * (speed * plumeScale);
                    if (smoke) p.startSize = UnityEngine.Random.Range(5f, 11f) * plumeScale * (float)UnitsPerMeter;
                }
                particles.Emit(p, 1);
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
            var mouse = Mouse.current;
            if (mouse == null) return;
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0) cameraZoom = Mathf.Clamp(cameraZoom * Mathf.Exp(-Mathf.Sign(wheel) * (Mathf.Abs(wheel) <= 1f ? Mathf.Abs(wheel) : Mathf.Min(Mathf.Abs(wheel) / 120f, 4f)) * 0.5f), MinZoom, MaxZoom);
            if (mouse.middleButton.isPressed || mouse.rightButton.isPressed) {
                var delta = mouse.delta.ReadValue(); if (delta.sqrMagnitude > 0) { if (showMap) mapFollowRocket = false; else followRocket = false; }
                Vector3 worldDelta = Quaternion.Euler(0, 0, showMap ? 0 : cameraRotationDegrees) * new Vector3(delta.x, delta.y, 0);
                cameraOffset -= new Vector2(worldDelta.x, worldDelta.y) * (2f * cameraZoom / Mathf.Max(1, view.pixelHeight));
            }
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
            if (showRocketPath) { if (rocketPrediction != null) DrawOsculatingOrbit(rocket.Position, rocket.Velocity); DrawTrajectory(predictedPath); DrawImpact(rocketPrediction); }
            for (int i = 0; i < detachedPredictedPaths.Count; i++)
            {
                if (hiddenStagePaths.ContainsKey(i) && hiddenStagePaths[i]) continue;
                GUI.color = Color.HSVToRGB(Mathf.Repeat(.08f + i * .24f, 1f), .7f, 1f);
                if (stagePredictions[i] != null) DrawOsculatingOrbit(system.DetachedStages[i].Position, system.DetachedStages[i].Velocity);
                DrawTrajectory(detachedPredictedPaths[i]);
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
        // The dashed ellipse is the instantaneous two-body orbit, not a second
        // prediction through the atmosphere or through the Earth's surface.
        private void DrawOsculatingOrbit(DoubleVector2 position, DoubleVector2 velocity)
        {
            var earth = system.Bodies[1];
            var r = position - earth.Position; var v = velocity - earth.Velocity;
            double radius = r.Magnitude;
            if (radius <= earth.RadiusMeters) return;
            double energy = v.Magnitude * v.Magnitude / 2 - earth.Mu / radius;
            double h = r.X * v.Y - r.Y * v.X;
            if (energy >= 0 || Math.Abs(h) < 1e-8) return;
            var eccentricity = r * ((v.Magnitude * v.Magnitude - earth.Mu / radius) / earth.Mu)
                - v * (CollisionManager.Dot(r, v) / earth.Mu);
            double e = eccentricity.Magnitude;
            if (e >= 1) return;
            var axis = e > 1e-8 ? eccentricity / e : r / radius;
            var perpendicular = new DoubleVector2(-axis.Y, axis.X);
            double p = h * h / earth.Mu;
            const int segments = 256;
            var oldColor = GUI.color;
            GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, .35f);
            for (int i = 0; i < segments; i += 2)
            {
                double a = 2 * Math.PI * i / segments, b = 2 * Math.PI * (i + 1) / segments;
                double ra = p / (1 + e * Math.Cos(a)), rb = p / (1 + e * Math.Cos(b));
                if (ra <= earth.RadiusMeters || rb <= earth.RadiusMeters || ra > 1e11 || rb > 1e11) continue;
                var pa = (axis * Math.Cos(a) + perpendicular * Math.Sin(a)) * ra;
                var pb = (axis * Math.Cos(b) + perpendicular * Math.Sin(b)) * rb;
                if (((pa + pb) * .5).Magnitude <= earth.RadiusMeters) continue;
                var sa = view.WorldToScreenPoint(ToRenderPosition(pa));
                var sb = view.WorldToScreenPoint(ToRenderPosition(pb));
                if (sa.z > 0 && sb.z > 0)
                    DrawGuiLine(new Vector2(sa.x, Screen.height - sa.y), new Vector2(sb.x, Screen.height - sb.y), 1.5f);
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















