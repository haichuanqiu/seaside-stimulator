using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public interface IIslandPreviewEnvironment
    {
        void ConfigurePreview(Camera camera);
    }

    public sealed class IslandPreviewPanel : MonoBehaviour
    {
        public RawImage image;
        public Camera previewCamera;
        GameObject environment;
        RenderTexture texture;
        ArrivalIslandDefinition current;
        public void Show(ArrivalIslandDefinition island)
        {
            if(!island||!island.environmentPrefab)return;
            if(current!=island)
            {
                if(environment){environment.SetActive(false);Destroy(environment);}
                environment=Instantiate(island.environmentPrefab);environment.name="Island purchase preview";environment.transform.position=new Vector3(10000,0,10000);current=island;
                environment.GetComponent<IIslandPreviewEnvironment>()?.ConfigurePreview(previewCamera);
            }
            if(!texture){texture=new RenderTexture(512,512,24){name="Island preview"};texture.Create();}else if(!texture.IsCreated())texture.Create();
            var target=environment.transform.TransformPoint(island.viewTarget);
            previewCamera.transform.SetPositionAndRotation(target+Vector3.up*180,Quaternion.Euler(90,0,0));previewCamera.orthographic=true;previewCamera.orthographicSize=Mathf.Max(20,island.mapHalfSize);previewCamera.nearClipPlane=.1f;previewCamera.farClipPlane=400;
            previewCamera.targetTexture=texture;previewCamera.enabled=true;image.texture=texture;
        }
        void OnDisable(){if(previewCamera)previewCamera.enabled=false;if(environment){environment.SetActive(false);Destroy(environment);environment=null;}current=null;}
        void OnDestroy(){if(previewCamera)previewCamera.targetTexture=null;if(texture){texture.Release();Destroy(texture);}}
    }
}
