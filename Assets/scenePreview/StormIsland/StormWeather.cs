using UnityEngine;

namespace Seaside.ReefIsles
{
    public sealed class StormWeather : MonoBehaviour
    {
        public Camera observer;
        public ParticleSystem rain;
        public Light lightning;
        float nextFlash, start;

        void OnEnable(){nextFlash=Time.time+9;}
        void LateUpdate()
        {
            if (observer && rain) rain.transform.position=observer.transform.position+Vector3.up*10;
            if (!lightning) return;
            float t=Time.time;
            if(t>=nextFlash){start=t;nextFlash=t+Random.Range(13f,28f);}
            float elapsed=t-start;
            lightning.intensity=start<=0?0:2.1f*Mathf.Exp(-elapsed*16)
                + (elapsed>.16f ? .95f*Mathf.Exp(-(elapsed-.16f)*28):0);
        }
    }
}