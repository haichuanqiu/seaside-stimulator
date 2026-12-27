using UnityEngine;

namespace PearlResort
{
    public sealed class LagoonSchool : MonoBehaviour
    {
        Transform[] fish;
        float phase;
        public void Setup(GameObject model, int seed)
        {
            phase = seed % 37;
            fish = new Transform[36];
            for (int i=0; i<fish.Length; i++)
            {
                fish[i] = Instantiate(model,transform,false).transform;
                fish[i].localScale *= .74f * (.85f + i%4*.08f);
            }
            Swim();
        }

        void Update()
        {
            if (fish == null) return;
            phase += Time.deltaTime;
            Swim();
        }

        void Swim()
        {
            for (int i=0; i<fish.Length; i++)
            {
                float f=(float)i/fish.Length;
                float a=phase*1.55f+i*2.4f;
                float radius=1+f*2.3f;
                var radial=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                fish[i].localPosition = radial*radius + Vector3.up*((f-1)*2+.19f*Mathf.Sin(a*2));
                fish[i].localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up,radial));
            }
        }
    }
}
