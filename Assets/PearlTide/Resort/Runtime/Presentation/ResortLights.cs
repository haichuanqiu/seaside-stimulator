using UnityEngine;

namespace PearlResort
{
    // Only built-in porch and pavilion lamps. Player-placed lights retain their own switches.
    public sealed class ResortLights : MonoBehaviour
    {
        static readonly int Daylight=Shader.PropertyToID("_PearlTideDaylight");
        Light[] lamps;
        float[] levels;

        void Awake()
        {
            lamps=GetComponentsInChildren<Light>(true);
            levels=System.Array.ConvertAll(lamps,lamp=>lamp.intensity);
        }

        void LateUpdate()
        {
            float dusk=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.74f,.03f,Shader.GetGlobalVector(Daylight).x));
            for(int i=0;i<lamps.Length;i++)
            {
                lamps[i].enabled=dusk>.01f;
                if(lamps[i].enabled)lamps[i].intensity=levels[i]*dusk;
            }
        }
    }
}
