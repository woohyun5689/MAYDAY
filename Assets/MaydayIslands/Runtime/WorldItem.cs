using UnityEngine;
namespace Mayday
{
    public class WorldItem : MonoBehaviour
    {
        public string id;
        public ItemKind kind;
        public float initialAmount;
        public Transform VisualRoot
        {
            get { var binding=MaydayPropVisuals.Binding(this);return binding?binding.transform:null; }
        }
        void Awake()
        {
            MaydayPropVisuals.Apply(this);
            FitCollider();
        }
        public void FitCollider()
        {
            // Existing scenes use one generic box that misses fuel handles and
            // extinguisher valves. Only the chosen visible art defines its size.
            var box=GetComponent<BoxCollider>();if(!box)return;
            bool found=false;var bounds=new Bounds();
            var visual=VisualRoot;
            foreach(var filter in (visual?visual:transform).GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh)continue;
                var renderer=filter.GetComponent<Renderer>();
                if(!renderer||!renderer.enabled)continue;
                bool visible=true;
                for(var node=filter.transform;node&&node!=transform;node=node.parent)
                    if(!node.gameObject.activeSelf){visible=false;break;}
                if(!visible)continue;
                var meshBounds=filter.sharedMesh.bounds;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                {
                    var corner=meshBounds.center+Vector3.Scale(meshBounds.extents,new Vector3(x,y,z));
                    var point=transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                    if(!found){bounds=new Bounds(point,Vector3.zero);found=true;}else bounds.Encapsulate(point);
                }
            }
            if(found){bounds.Expand(.06f);box.center=bounds.center;box.size=bounds.size;}
        }
    }
}
