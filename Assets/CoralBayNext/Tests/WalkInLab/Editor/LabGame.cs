using System;
using System.Reflection;
using CoralBayNext.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using CoralBayNext.Model.Buildings;

namespace CoralBayNext.Testing
{
    // The production entry point uses assembly-internal wiring. Keep that boundary intact and
    // bind it only here, so a renamed member fails the lab with its exact name.
    internal static class LabGame
    {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static MethodInfo Method(Type type, string name) => type.GetMethod(name, Members) ?? throw new MissingMethodException(type.Name, name);
        static PropertyInfo Property(Type type, string name) => type.GetProperty(name, Members) ?? throw new MissingMemberException(type.Name, name);
        static FieldInfo Field(Type type, string name) => type.GetField(name, Members) ?? throw new MissingFieldException(type.Name, name);
        static readonly FieldInfo NextOuting = Field(typeof(IslandResident), "nextOuting");
        static readonly PropertyInfo Current = Property(typeof(IslandResident), "Item");
        static readonly FieldInfo SeatOwner = Field(typeof(WalkFacility), "owner");
        static readonly PropertyInfo InUse = Property(typeof(WalkFacility), "InUse");
        static readonly PropertyInfo Holder = Property(typeof(WalkBeachBall), "Holder");
        static readonly PropertyInfo Thrower = Property(typeof(WalkBeachBall), "LastThrower");
        static readonly PropertyInfo Caught = Property(typeof(WalkBeachBall), "CaughtFrom");
        static readonly PropertyInfo Flight = Property(typeof(WalkBeachBall), "InFlight");

        internal static ResidentItem Activity(IslandResident actor) => (ResidentItem)Current.GetValue(actor);
        internal static void Suggest(IslandResident actor, ResidentItem item) => NextOuting.SetValue(actor, item);
        internal static Component Reservation(WalkFacility seat) => (Component)SeatOwner.GetValue(seat);
        internal static bool Crossing(IslandResident actor) => (bool)Field(typeof(IslandResident), "crossing").GetValue(actor);
        internal static Component Occupant(WalkFacility seat) => (bool)InUse.GetValue(seat) ? (Component)SeatOwner.GetValue(seat) : null;
        internal static Transform BallHolder(WalkBeachBall ball) => (Transform)Holder.GetValue(ball);
        internal static Transform LastThrower(WalkBeachBall ball) => (Transform)Thrower.GetValue(ball);
        internal static Transform CaughtFrom(WalkBeachBall ball) => (Transform)Caught.GetValue(ball);
        internal static bool InFlight(WalkBeachBall ball) => (bool)Flight.GetValue(ball);
        static readonly FieldInfo Yaw = Field(typeof(IslandWalkPlayer), "yaw");
        static readonly FieldInfo Pitch = Field(typeof(IslandWalkPlayer), "pitch");
        static readonly FieldInfo AimedSeat = Field(typeof(IslandWalkPlayer), "aimedSeat");
        static readonly PropertyInfo AimRay = Property(typeof(IslandWalkPlayer), "Aim");
        static readonly PropertyInfo View = Property(typeof(IslandWalkPlayer), "ViewCamera");
        internal static Ray Aim(IslandWalkPlayer player) => (Ray)AimRay.GetValue(player);
        internal static bool AimingAt(IslandWalkPlayer player, WalkFacility seat) => (WalkFacility)AimedSeat.GetValue(player) == seat;
        internal static void ConfirmFacility(IslandWalkPlayer player) =>
            Method(typeof(IslandWalkPlayer), "UseSeat").Invoke(player, new object[] { true, false, Vector3.zero, 0f });
        internal static void Primary(IslandWalkPlayer player)
        {
            var bag = player.GetComponentInChildren<WalkBackpack>();
            var type = typeof(WalkBackpack);
            var right = (WalkHeldItem)Field(type, "rightItem").GetValue(bag);
            if (!right) right = (WalkHeldItem)Field(type, "emptyRight").GetValue(bag);
            var input = new HandInput { primaryPressed = true, actions = HandAction.Primary };
            var dispatch = Method(type, "Dispatch");
            var claimed = (HandAction)dispatch.Invoke(bag, new object[] { right, Property(type,"HandsAvailable").GetValue(bag), input, HandAction.None });
            dispatch.Invoke(bag, new object[] { Field(type,"equipped").GetValue(bag), Property(type,"Available").GetValue(bag), input, claimed });
        }
        internal static void LookAt(IslandWalkPlayer player, Vector3 point)
        {
            var camera = (Camera)View.GetValue(player);
            var ray = point - camera.transform.position;
            Yaw.SetValue(player, Mathf.Atan2(ray.x, ray.z) * Mathf.Rad2Deg);
            Pitch.SetValue(player, -Mathf.Atan2(ray.y, new Vector2(ray.x, ray.z).magnitude) * Mathf.Rad2Deg);
        }
        static readonly PropertyInfo Partner = Property(typeof(IslandResident), "partner");
        internal static bool HasPartner(IslandResident actor) => (IslandResident)Partner.GetValue(actor);
        internal static void WaitForInvitation(IslandResident actor)
        {
            // The fixture arranges an available partner during Live's initial outdoor rest.
            if (!(bool)Property(typeof(IslandResident), "CanJoin").GetValue(actor))
                throw new InvalidOperationException("Invitee was already busy when arranging the pair.");
            actor.StopAllCoroutines();
        }
        internal static void ResumeDecisions(IslandResident actor) =>
            actor.StartCoroutine((System.Collections.IEnumerator)Method(typeof(IslandResident), "Live").Invoke(actor, null));

        internal sealed class Clock : IIslandDayNightController, IIslandDayNightEnvironment
        {
            public float Hour { get; private set; }
            public Light Sun { get; set; }
            public Light Moon => null;
            public bool IsPaused => true;
            public void SetHour(float hour) => Hour = Mathf.Repeat(hour, 24f);
            public void SetPaused(bool paused, IslandClockPause reason = IslandClockPause.Manual) { }
            public IIslandDayNightController DayNight => this;
            public void ActivateLighting() { }
            public void DeactivateLighting() { }
        }

        internal static IslandResidents Start(Transform world, Transform spawn, Clock clock, out IslandWalkPlayer player)
        {
            // All authored prefab instances are local to the test scene. Activate the real player after setup.
            player = world.GetComponentInChildren<IslandWalkPlayer>(true);
            player.gameObject.SetActive(true);
            var camera = world.GetComponentInChildren<Camera>();
            player.Initialize(camera, spawn.position, spawn.eulerAngles.y);
            Property(typeof(IslandWalkPlayer), "WorldRoot").SetValue(player, world);
            var services = new GameObject("Walk In lab services");
            services.transform.SetParent(world, false);
            var island = services.AddComponent<IslandController>();
            island.islandScope = services.AddComponent<IslandScopeManager>();
            Field(typeof(IslandScopeManager), "environmentLighting").SetValue(island.islandScope, clock);
            var events = new GameObject("Walk In input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(services.transform, false);
            var backpack = player.GetComponentInChildren<WalkBackpack>(true);
            Method(typeof(WalkBackpack), "Bind").Invoke(backpack, new object[] { island, null });

            // The reward system uses its normal economy, backed by an editor Temp file.
            var editorHost = new GameObject("Wallet layout source");
            editorHost.transform.SetParent(services.transform, false);
            editorHost.SetActive(false);
            var buildingEditor = editorHost.AddComponent<IslandBuildingEditor>();
            var wallet = services.AddComponent<GlobalEconomyManager>();
            string path = System.IO.Path.GetFullPath(UnityEditor.FileUtil.GetUniqueTempPathInProject()) + ".json";
            var economy = new EconomyManager(path, 0, Array.Empty<ArrivalIslandDefinition>(), buildingEditor.WorldData, DateTime.UtcNow);
            Property(typeof(GlobalEconomyManager), "Economy").SetValue(wallet, economy);

            foreach (var view in world.GetComponentsInChildren<WaterSlideView>())
                view.Sync(new SlideNode(), null);
            var residents = services.AddComponent<IslandResidents>();
            Physics.SyncTransforms();
            Method(typeof(IslandResidents), "Initialize").Invoke(residents, new object[] { player, world, world, world.position, clock });
            return residents;
        }
    }
}
