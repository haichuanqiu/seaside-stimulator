using UnityEngine;

namespace PearlResort
{
    public sealed class Collectible : MonoBehaviour
    {
        public Reef reef {get;private set;}
        public Plot shell {get;private set;}
        public Item Kind=>reef==null?Item.Shell:Item.Branch+reef.stock[0];

        public static void Attach(GameObject root,Reef reef,Plot shell)
        {
            var pickup=root.AddComponent<Collectible>();
            pickup.reef=reef;pickup.shell=shell;
            var trigger=root.AddComponent<SphereCollider>();
            trigger.isTrigger=true;trigger.radius=.18f;
            trigger.center=Vector3.up*.12f;
        }
    }
}
