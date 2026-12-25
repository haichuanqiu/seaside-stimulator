using UnityEngine;
using UnityEngine.SceneManagement;
using PearlTide.Presentation;
using PearlWater;

namespace PearlResort
{
    // GoodWater detects kinematic bodies for splash wakes. Keep that probe off
    // the player rig so rotating into the diving pose never moves the contact.
    internal sealed class Lagoon : System.IDisposable
    {
        readonly IslandPlay player;
        readonly GoodWaterSurface sea;
        readonly ISandWalkerTracks tracks;
        readonly Rigidbody contact;

        public Lagoon(IslandPlay player,GoodWaterSurface sea)
        {
            this.player=player;
            this.sea=sea;
            tracks=sea.CreateWalkerTracks(sea.gameObject.scene.GetPhysicsScene(),.28f);
            var probe=new GameObject("Wading contact"){layer=2};
            var body=probe.AddComponent<CapsuleCollider>();
            body.radius=.26f;body.height=1.48f;body.excludeLayers=~0;
            contact=probe.AddComponent<Rigidbody>();
            contact.isKinematic=true;contact.useGravity=false;
        }

        public void Present()
        {
            sea.firstPersonCamera=player.IsBuilding?null:player.eye;
            var feet=player.InWater?player.SwimmerPosition:player.Feet;
            contact.position=feet+Vector3.up*(player.InWater?0:.74f);
            tracks.Tick(feet,!player.InWater&&!player.IsBuilding,sea.SampleHeight(feet)-feet.y,Time.deltaTime);
        }

        public void Dispose()
        {
            if(contact)Object.Destroy(contact.gameObject);
        }
    }
}
