using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CoralBayNext.Testing
{
    public enum LabCase { Observe, NpcFacility, NpcThrow, NpcPass, PlayerFacility, PlayerThrow, NpcReturn, InterruptFacility, InterruptPair, InterruptHost }
    public enum LabAge { Household, Child, Youth, Adult }

    [Serializable]
    public sealed class LabOptions
    {
        public LabCase scenario = LabCase.Observe;
        public string station = "Lounger";
        public LabAge firstResidentAge;
        public int residents = 2, seed = 41;
        public float hour = 12f, timeout = 90f, speed = 1f;
        public bool stopOnResult, automaticPlayerInput;
    }

    [Serializable]
    public sealed class LabReport
    {
        public string runId, status, message, occupant, holder, thrower;
        public LabOptions options;
        public float seconds;
        public Vector3 targetPosition;
        public int residentCount;
        public string[] residents = Array.Empty<string>();
        public List<string> events = new();
    }

    [InitializeOnLoad]
    public static class WalkInLab
    {
        public const string ScenePath = "Assets/CoralBayNext/Tests/WalkInLab/WalkInLab.unity";
        const string Prefix = "CoralBayNext.WalkInLab.";
        static LabReport report;
        static Transform world, station;
        static ResidentItem target;
        static IslandResidents population;
        static IslandWalkPlayer player;
        static IslandResident[] actors;
        static LabGame.Clock clock;
        static InputSettings originalInput, labInput;
        static string originalSlot;
        static UnityEngine.Random.State originalRandom;
        static float originalSpeed, began, lastSnapshot;
        static double startupDeadline;
        static bool scoped, arranged, used, held, thrown;
        static int frame;
        static Component previousOccupant;
        static Transform previousHolder;
        static IslandResident waitingPartner;
        static Vector3 startingBallPosition;
        static LabPlayerInput controls;
        static int interruptedFrame;
        static TrayObservation trayObservation;

        static WalkInLab()
        {
            EditorApplication.playModeStateChanged += Transition;
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        public static string Run(LabOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before starting a new lab run.");
            if (!Enum.IsDefined(typeof(LabCase), options.scenario) || !Enum.IsDefined(typeof(LabAge), options.firstResidentAge) ||
                options.residents < 0 || options.residents > 4 ||
                options.timeout < 1 || options.timeout > 600 || options.speed < .25f || options.speed > 4 ||
                options.hour < 0 || options.hour >= 24 || !float.IsFinite(options.hour + options.speed + options.timeout) ||
                (options.scenario != LabCase.Observe && string.IsNullOrWhiteSpace(options.station)) ||
                (IsNpc(options.scenario) && options.residents == 0) || (NeedsPartner(options.scenario) && options.residents < 2))
                throw new ArgumentException("Check station, population (0–4, pass needs 2), hour [0,24), timeout [1,600], and speed [0.25,4].");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (!scene) throw new InvalidOperationException("Missing " + ScenePath);
            SessionState.SetString(Prefix + "options", JsonUtility.ToJson(options));
            SessionState.SetString(Prefix + "previous", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Prefix + "launched", true);
            string id = Guid.NewGuid().ToString("N");
            SessionState.SetString(Prefix + "report", JsonUtility.ToJson(new LabReport { runId = id, status = "Starting", options = options }));
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
            return id;
        }

        public static string Run(string scenario, string station, int residents = 2, int seed = 41, float hour = 12,
            float timeout = 90, float speed = 1, bool stopOnResult = true, bool automaticPlayerInput = true) =>
            Run(new LabOptions { scenario = (LabCase)Enum.Parse(typeof(LabCase), scenario, true), station = station,
                residents = residents, seed = seed, hour = hour, timeout = timeout, speed = speed, stopOnResult = stopOnResult, automaticPlayerInput = automaticPlayerInput });

        public static string Status() => report == null ? SessionState.GetString(Prefix + "report", "{}") : JsonUtility.ToJson(report);
        public static bool Ready => arranged && report != null && player && SceneManager.GetActiveScene().path == ScenePath;
        public static IslandWalkPlayer Player => Ready ? player : null;
        public static IReadOnlyList<IslandResident> Residents => Ready ? actors : Array.Empty<IslandResident>();
        public static T Station<T>(string name) where T : Component =>
            Ready ? world.Find("Stations/" + name)?.GetComponentInChildren<T>() : null;
        public static void SetHour(float hour)
        {
            if (!Ready || !float.IsFinite(hour) || hour < 0 || hour >= 24) throw new ArgumentException("Requires a ready lab and an hour in [0,24).");
            clock.SetHour(hour);
            Event("Clock: " + hour);
        }
        public static void Stop()
        {
            if (EditorApplication.isPlaying && SceneManager.GetActiveScene().path == ScenePath) EditorApplication.ExitPlaymode();
        }
        static bool NeedsPartner(LabCase test) => test == LabCase.NpcPass || test == LabCase.InterruptPair || test == LabCase.InterruptHost;
        static bool IsNpc(LabCase test) => test == LabCase.NpcFacility || test == LabCase.NpcThrow || NeedsPartner(test) || test == LabCase.NpcReturn || test == LabCase.InterruptFacility;
        static bool Active => report != null && (report.status == "Starting" || report.status == "Running");
        static void Transition(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SceneManager.GetActiveScene().path == ScenePath)
            {
                var json = SessionState.GetBool(Prefix + "launched", false) ? SessionState.GetString(Prefix + "options", "") : "";
                report = json.Length == 0 ? new LabReport { runId = Guid.NewGuid().ToString("N"), status = "Starting", options = new LabOptions() }
                    : JsonUtility.FromJson<LabReport>(SessionState.GetString(Prefix + "report", ""));
                try { Setup(); } catch (Exception e) { Finish("Failed", e.GetBaseException().Message); }
            }
            if (state == PlayModeStateChange.ExitingPlayMode && report != null)
            {
                if (Active) Finish("Stopped", report.options.scenario == LabCase.Observe ? "Observation ended." : "Stopped before a terminal observation.");
                Save();
                if (scoped)
                {
                    IslandSaveSlot.Select(originalSlot);
                    Time.timeScale = originalSpeed;
                    UnityEngine.Random.state = originalRandom;
                    InputSystem.settings = originalInput;
                    if (labInput) UnityEngine.Object.Destroy(labInput);
                    scoped = false;
                }
                report = null;
                actors = null;
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Prefix + "launched", false))
            {
                string path = SessionState.GetString(Prefix + "previous", "");
                EditorSceneManager.playModeStartScene = path.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                SessionState.SetBool(Prefix + "launched", false);
            }
        }

        static void Setup()
        {
            arranged = false;
            var opt = report.options;
            world = SceneManager.GetActiveScene().GetRootGameObjects().Single(o => o.name == "Walk In Lab").transform;
            var homes = world.Find("Homes");
            for (int i = 0; i < homes.childCount; i++)
            {
                var home = homes.GetChild(i);
                home.gameObject.SetActive(i < opt.residents);
                if (i == 0 && opt.firstResidentAge != LabAge.Household)
                {
                    // Known single-resident household seeds. Production chooses both the age and matching avatar.
                    string[] households = { "A", "A0", "A2", "A4" };
                    home.GetComponent<WalkLandmark>().householdId = households[(int)opt.firstResidentAge];
                }
                // Directed tests begin outdoors. Observe keeps the normal chance of waking up at home.
                if (IsNpc(opt.scenario)) home.GetComponent<WalkLandmark>().attraction = 0;
            }
            var spawn = world.Find("Player spawn");
            if (opt.scenario != LabCase.Observe)
            {
                station = world.Find("Stations/" + opt.station);
                if (!station || !station.Find("Approach")) throw new ArgumentException("Unknown station or missing Approach: " + opt.station);
                if (!IsNpc(opt.scenario))
                {
                    spawn.position = station.Find("Approach").position;
                    spawn.LookAt(new Vector3(station.position.x, spawn.position.y, station.position.z));
                }
            }
            originalRandom = UnityEngine.Random.state;
            originalSpeed = Time.timeScale;
            originalInput = InputSystem.settings;
            string key = IslandSaveSlot.PreferenceKey("lab");
            originalSlot = key.Length == 3 ? "" : key.Substring(4);
            scoped = true;
            labInput = UnityEngine.Object.Instantiate(originalInput);
            InputSystem.settings = labInput;
            labInput.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            IslandSaveSlot.Select("WalkInLab");
            UnityEngine.Random.InitState(opt.seed);
            Time.timeScale = opt.speed;
            clock = new LabGame.Clock { Sun = world.GetComponentInChildren<Light>() };
            clock.SetHour(opt.hour);
            population = LabGame.Start(world, spawn, clock, out player);
            bool facility = opt.scenario == LabCase.NpcFacility || opt.scenario == LabCase.PlayerFacility || opt.scenario == LabCase.InterruptFacility;
            target = opt.scenario == LabCase.Observe ? null : facility
                ? station.GetComponentInChildren<WalkFacility>() : station.GetComponentInChildren<WalkBeachBall>();
            if (opt.scenario != LabCase.Observe && !target) throw new ArgumentException("Station has no matching item for " + opt.scenario);
            trayObservation = target is RefreshmentTray tray ? new TrayObservation(tray) : null;
            if (opt.automaticPlayerInput && (opt.scenario == LabCase.PlayerFacility || opt.scenario == LabCase.PlayerThrow))
            {
                controls = new LabPlayerInput(player, target);
            }
            actors = null;
            arranged = used = held = thrown = false;
            previousHolder = null; previousOccupant = null;
            waitingPartner = null;
            interruptedFrame = -1;
            frame = -1; began = Time.time; lastSnapshot = -1;
            startupDeadline = EditorApplication.timeSinceStartup + 30;
            Event("Waiting for the residents and navigation mesh");
        }

        static void Tick()
        {
            if (!Active || !EditorApplication.isPlaying || EditorApplication.isPaused || frame == Time.frameCount) return;
            frame = Time.frameCount;
            try
            {
                if (!arranged)
                {
                    actors = population.GetComponentsInChildren<IslandResident>();
                    if (actors.Length != report.options.residents)
                    {
                        if (EditorApplication.timeSinceStartup > startupDeadline) Finish("Failed", "Population not ready: " + actors.Length);
                        return;
                    }
                    Array.Sort(actors, (a,b) => string.CompareOrdinal(a.name,b.name));
                    if (actors.Length > 0 && report.options.firstResidentAge != LabAge.Household &&
                        actors[0].Age.ToString() != report.options.firstResidentAge.ToString())
                        throw new InvalidOperationException("Household produced a different age than requested.");
                    if (IsNpc(report.options.scenario))
                    {
                        var point = station.Find("Approach").position;
                        for (int i = 0; i < actors.Length; i++)
                        {
                            var agent = actors[i].GetComponent<NavMeshAgent>();
                            if (!NavMesh.SamplePosition(point + Vector3.forward * (i * 3f), out var hit, 3, agent.areaMask) || !agent.Warp(hit.position))
                                throw new InvalidOperationException("Cannot place resident near " + station.name);
                        }
                        LabGame.Suggest(actors[0], target);
                        if (target is WalkBeachBall placedBall) startingBallPosition = placedBall.transform.position;
                        Event("Suggested " + station.name + " to " + actors[0].name);
                        if (NeedsPartner(report.options.scenario))
                        {
                            waitingPartner = actors[1];
                            LabGame.WaitForInvitation(waitingPartner);
                            Event("Available playmate: " + waitingPartner.name);
                        }
                    }
                    arranged = true; began = Time.time; report.status = "Running";
                    Event("Ready"); Save();
                }
                if ((IsNpc(report.options.scenario) || controls != null) && player.Paused) player.SetPaused(false);
                controls?.Tick();
                report.seconds = Time.time - began;
                if (waitingPartner && LabGame.HasPartner(waitingPartner))
                {
                    Event("Invitation accepted: " + waitingPartner.name);
                    LabGame.ResumeDecisions(waitingPartner);
                    waitingPartner = null;
                }
                if (Time.time >= lastSnapshot)
                {
                    report.residentCount = actors.Length;
                    if (target) report.targetPosition = target.transform.position;
                    report.residents = actors.Select(a => $"{a.name} | {a.Age} | {a.transform.position:F1} | {(LabGame.Activity(a) ? LabGame.Activity(a).name : "no item")}").ToArray();
                    lastSnapshot = Time.time + .5f;
                }
                if (target is WalkFacility seat) CheckFacility(seat);
                if (target is WalkBeachBall ball) CheckBall(ball);
                if (Active && report.options.scenario != LabCase.Observe && report.seconds > report.options.timeout)
                    Finish("Failed", $"Timed out at {station.name}. Target at {report.targetPosition:F2}; see the event history and resident positions.");
            }
            catch (Exception e) { Finish("Failed", e.GetBaseException().Message); }
        }

        static void CheckFacility(WalkFacility seat)
        {
            if (report.options.scenario == LabCase.InterruptFacility)
            {
                var actor = actors[0];
                if (interruptedFrame < 0)
                {
                    var agent = actor.GetComponent<NavMeshAgent>();
                    bool moving = seat is WalkSlide ? LabGame.Crossing(actor) : agent.hasPath && agent.remainingDistance > .5f;
                    if (!moving || LabGame.Reservation(seat) != actor || LabGame.Occupant(seat)) return;
                    seat.enabled = false;
                    interruptedFrame = frame;
                    if (LabGame.Reservation(seat) || agent.hasPath)
                        throw new InvalidOperationException("Invalidation left a reservation or navigation path.");
                }
                else if (LabGame.Activity(actor) != seat && !LabGame.Crossing(actor))
                    Finish("Passed", "Invalidated facility released its route and the resident left the activity.");
                else if (frame - interruptedFrame > 12)
                    Finish("Failed", "Resident kept the invalidated approach or climb.");
                return;
            }
            Component who = LabGame.Occupant(seat);
            trayObservation?.Sample(who);
            if (who == previousOccupant) return;
            previousOccupant = who;
            report.occupant = who ? who.name : "";
            Event(who ? "Occupied: " + who.name : "Released");
            Component expected = report.options.scenario == LabCase.PlayerFacility ? (Component)player : actors[0];
            if (who == expected) used = true;
            else if (used) Finish("Passed", trayObservation?.Result ?? "Expected actor used and released the facility.");
        }

        static void CheckBall(WalkBeachBall ball)
        {
            Transform who = LabGame.BallHolder(ball), from = LabGame.LastThrower(ball);
            report.holder = who ? who.name : "";
            report.thrower = from ? from.name : "";
            bool playerCase = report.options.scenario == LabCase.PlayerThrow;
            Transform expected = playerCase ? player.transform : actors[0].transform;
            if (who != previousHolder)
            {
                if (who) Event("Held: " + who.name);
                previousHolder = who;
            }
            if (who == expected) held = true;
            if (!thrown && held && from == expected && LabGame.InFlight(ball))
            {
                thrown = true;
                Event("Airborne: " + from.name);
                if (report.options.scenario == LabCase.PlayerThrow || report.options.scenario == LabCase.NpcThrow)
                    Finish("Passed", "Observed pickup and physical throw.");
            }
            if (report.options.scenario == LabCase.NpcPass && thrown && who && who != expected &&
                who.GetComponent<IslandResident>() && LabGame.CaughtFrom(ball) == expected)
                Finish("Passed", "Another resident caught the throw in flight.");
            if (report.options.scenario == LabCase.InterruptHost)
            {
                var guest = actors[1];
                if (interruptedFrame < 0 && thrown && LabGame.HasPartner(guest) && LabGame.InFlight(ball))
                {
                    actors[0].gameObject.SetActive(false);
                    interruptedFrame = frame;
                    if (LabGame.HasPartner(guest) || LabGame.HasPartner(actors[0]) || LabGame.BallHolder(ball) ||
                        guest.GetComponent<NavMeshAgent>().hasPath)
                        throw new InvalidOperationException("Departing host left a participant, item or route claimed.");
                    Event("Host left during a pass");
                }
                else if (interruptedFrame >= 0 && (LabGame.Activity(guest) || guest.GetComponent<NavMeshAgent>().hasPath))
                    Finish("Passed", "Surviving guest selected a new activity or route after the host left.");
                return;
            }
            if (report.options.scenario == LabCase.InterruptPair && interruptedFrame < 0 &&
                who == actors[1].transform && LabGame.HasPartner(actors[1]))
            {
                actors[1].gameObject.SetActive(false);
                interruptedFrame = frame;
                if (LabGame.HasPartner(actors[0]) || LabGame.HasPartner(actors[1]) || LabGame.BallHolder(ball))
                    throw new InvalidOperationException("Departing catcher retained the pair or the ball.");
                Event("Catcher left with the ball in hand");
            }
            if ((report.options.scenario == LabCase.NpcReturn || (report.options.scenario == LabCase.InterruptPair && interruptedFrame >= 0)) && thrown && !who && !LabGame.InFlight(ball) &&
                LabGame.Activity(actors[0]) != ball && Vector3.Distance(startingBallPosition, ball.transform.position) < .4f)
                Finish("Passed", "Ball released near its original position after play.");
        }

        static void Event(string message)
        {
            if (report.events.Count == 32) report.events.RemoveAt(0);
            report.events.Add($"{report.seconds:F1}s {message}");
        }
        static void OnLog(string text, string trace, LogType type)
        {
            if (Active && (type == LogType.Exception || type == LogType.Error || type == LogType.Assert))
                Finish("Failed", text + "\n" + trace);
        }
        static void Save() => SessionState.SetString(Prefix + "report", JsonUtility.ToJson(report));
        static void Finish(string status, string message)
        {
            if (!Active) return;
            report.status = status; report.message = message; Event(status); Save();
            controls = null;
            if (waitingPartner)
            {
                if (status != "Stopped" && !report.options.stopOnResult) LabGame.ResumeDecisions(waitingPartner);
                waitingPartner = null;
            }
            if (report.options.stopOnResult && status != "Stopped") EditorApplication.delayCall += Stop;
        }
    }
}
