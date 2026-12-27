using System.Linq;
using UnityEngine;

namespace AreArpg.UnityClient
{
    // Private decorative pavement has no colliders. Sample only its actual triangles
    // for the presentation of feet; movement and saves continue to use the DEM.
    public sealed partial class ArenaRuntime
    {
        private Vector3[] _resourcePavingVertices;
        private int[] _resourcePavingIndices;
        private Bounds _resourcePavingBounds;

        private void CollectResourcePaving(GameObject[] roots)
        {
            ClearResourcePaving();
            var wildwood=roots.FirstOrDefault(r=>r!=null&&r.name=="Wildwood");
            var paving=wildwood!=null?wildwood.transform.Find("Wildwood - Pilgerpflaster/Art_"+WildwoodPilgerpfadKey):null;
            var filter=paving!=null?paving.GetComponent<MeshFilter>():null;
            var renderer=paving!=null?paving.GetComponent<MeshRenderer>():null;
            var mesh=filter!=null?filter.sharedMesh:null;
            if(mesh==null||!mesh.isReadable||renderer==null||!renderer.enabled)return;
            _resourcePavingVertices=mesh.vertices;
            for(int i=0;i<_resourcePavingVertices.Length;i++)
                _resourcePavingVertices[i]=paving.TransformPoint(_resourcePavingVertices[i]);
            _resourcePavingIndices=mesh.triangles;
            _resourcePavingBounds=renderer.bounds;
        }

        private void ClearResourcePaving()
        {
            _resourcePavingVertices=null;_resourcePavingIndices=null;
        }

        private float VisibleResourceFloor(float x,float z,float terrain)
        {
            if(_resourceLand==null)return terrain;
            if(_resourceLand.InMansion)return VisibleMansionFloor(x,z,terrain);
            if(_resourcePavingVertices==null||_resourcePavingIndices==null||
                x<_resourcePavingBounds.min.x-.002f||x>_resourcePavingBounds.max.x+.002f||
                z<_resourcePavingBounds.min.z-.002f||z>_resourcePavingBounds.max.z+.002f)return terrain;
            float top=terrain;
            for(int i=0;i+2<_resourcePavingIndices.Length;i+=3)
            {
                Vector3 a=_resourcePavingVertices[_resourcePavingIndices[i]],
                    b=_resourcePavingVertices[_resourcePavingIndices[i+1]],
                    c=_resourcePavingVertices[_resourcePavingIndices[i+2]];
                float ux=b.x-a.x,uz=b.z-a.z,vx=c.x-a.x,vz=c.z-a.z;
                float det=ux*vz-uz*vx;
                if(Mathf.Abs(det)<1e-6f)continue;
                float px=x-a.x,pz=z-a.z;
                float u=(px*vz-pz*vx)/det,v=(ux*pz-uz*px)/det;
                // Sub-millimetre rounding is real at the world offset (2048 m).
                // Include the actual road boundary without accepting another surface.
                if(u<-.001f||v<-.001f||u+v>1.001f)continue;
                float height=a.y+u*(b.y-a.y)+v*(c.y-a.y);
                // The authored paving is 4.8 cm above the DEM; never lift to a
                // misplaced or unrelated decorative mesh far above canonical ground.
                if(height>=terrain&&height-terrain<=.18f)top=Mathf.Max(top,height);
            }
            return top;
        }
    }
}

