using System.Collections.Generic;
using UnityEngine;
namespace Mayday
{
    public class MaydayVisibility : MonoBehaviour
    {
        struct Detail {public GameObject objectRef;public Vector3 position;public float distance;}
        readonly List<Detail> details=new();float next;
        void Start()
        {
            var environment=transform.Find(MaydayArchipelago.EnvironmentName);if(!environment)return;
            foreach(var group in environment.GetComponentsInChildren<MaydaySceneryGroup>())
                details.Add(new Detail{objectRef=group.gameObject,position=group.transform.position,distance=group.visibleDistance});
            foreach(Transform island in environment)foreach(Transform item in island)
            {
                float range=item.name=="Palm"||item.name=="Coastal boulder"?850:item.name=="Trade wind cloud"?2700:0;
                if(range>0)details.Add(new Detail{objectRef=item.gameObject,position=item.position,distance=range});
            }
        }
        void Update()
        {
            if(Time.unscaledTime<next||!Camera.main)return;next=Time.unscaledTime+.5f;
            var view=Camera.main.transform.position;
            foreach(var detail in details)if(detail.objectRef)detail.objectRef.SetActive((detail.position-view).sqrMagnitude<detail.distance*detail.distance);
        }
    }
}
