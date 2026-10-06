using System.Collections.Generic;
using UnityEngine;
namespace Mayday
{
    public class MaydayVisibility : MonoBehaviour
    {
        struct Detail {public Renderer[] renderers;public Vector3 position;public float distance;}
        readonly List<Detail> details=new();float next;
        void Start()
        {
            var environment=transform.Find(MaydayArchipelago.EnvironmentName);if(!environment)return;
            foreach(var group in environment.GetComponentsInChildren<MaydaySceneryGroup>())
                AddDetail(group.gameObject,group.visibleDistance);
            foreach(Transform island in environment)foreach(Transform item in island)
            {
                float range=item.name=="Palm"||item.name=="Coastal boulder"?850:item.name=="Trade wind cloud"?2700:0;
                if(range>0)AddDetail(item.gameObject,range);
            }
        }
        void AddDetail(GameObject root,float distance)
        {
            var renderers=new List<Renderer>();
            foreach(var renderer in root.GetComponentsInChildren<Renderer>())
                if(renderer.enabled)renderers.Add(renderer);
            details.Add(new Detail{renderers=renderers.ToArray(),position=root.transform.position,distance=distance});
        }
        void Update()
        {
            if(Time.unscaledTime<next||!Camera.main)return;next=Time.unscaledTime+.5f;
            var view=Camera.main.transform.position;
            // Rendering distance must not remove rocks/trees from host physics
            // while another crew member is exploring a different island.
            foreach(var detail in details)
            {
                bool visible=(detail.position-view).sqrMagnitude<detail.distance*detail.distance;
                foreach(var renderer in detail.renderers)if(renderer)renderer.enabled=visible;
            }
        }
        void OnDisable()
        {
            foreach(var detail in details)
                foreach(var renderer in detail.renderers)if(renderer)renderer.enabled=true;
        }
    }
}
