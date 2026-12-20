using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    // Three reusable fruit-tree forms with tapered boughs and folded leaves, no billboard planes.
    public sealed class Orchard : MonoBehaviour
    {
        readonly Mesh[] trees=new Mesh[3];
        readonly Material[] surfaces=new Material[4];
        readonly System.Random rng=new System.Random(1812);
        float Next(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());

        public void Grow()
        {
            surfaces[0]=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            surfaces[0].color=new Color32(92,71,51,255);
            surfaces[0].SetFloat("_Smoothness",.16f);
            for(int i=0;i<3;i++)
            {
                trees[i]=Crown(i);
                var m=new Material(Shader.Find("Echoverse/RealisticFoliage"));
                m.SetColor("_BaseColor",new[]{new Color32(73,95,43,255),new Color32(114,130,56,255),new Color32(151,153,66,255)}[i]);
                m.SetFloat("_IsDeciduous",1);
                m.SetFloat("_WindAmplitude",.045f);
                m.SetFloat("_WindFlutter",.012f);
                surfaces[i+1]=m;
            }
            foreach(var c in new[]{new Vector2(109,-124),new Vector2(-122,-159)})
            {
                for(int i=0;i<7;i++)
                    Tree(c.x-14+i*4.7f,c.y-9+Next(-1,1),Next(.67f,1));
                Tree(c.x-2,c.y+7,1.1f);
                Tree(c.x+2,c.y+9,1.23f);
                Tree(c.x-13,c.y+4,1.4f);
                Tree(c.x+13,c.y+4,1.18f);
            }
            foreach(var p in new Vector2[]{new(78,-77),new(90,-88),new(103,-86),new(114,-76),new(101,-64),new(86,-67),new(82,-57),new(89,-49),new(99,-51)})
                Tree(p.x,p.y,Next(.92f,1.32f));
        }

        void Tree(float x,float z,float size)
        {
            var o=new GameObject("Orchard pear");
            o.transform.SetParent(transform,false);
            o.transform.position=new Vector3(x,WorldTopology.SampleHeight(x,z)-.15f,z);
            o.transform.localScale=Vector3.one*size;
            o.transform.rotation=Quaternion.Euler(0,Next(0,360),0);
            o.AddComponent<MeshFilter>().sharedMesh=trees[rng.Next(3)];
            o.AddComponent<MeshRenderer>().sharedMaterials=surfaces;
            var trunk=o.AddComponent<CapsuleCollider>();
            trunk.center=Vector3.up*1.15f;
            trunk.height=2.3f;
            trunk.radius=.16f;
        }

        Mesh Crown(int variation)
        {
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var faces=new[]{new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            void Add(Vector3 p,float u,float t){v.Add(p);uv.Add(new Vector2(u,t));}
            void Branch(Vector3 a,Vector3 b,float start,float end)
            {
                var rot=Quaternion.FromToRotation(Vector3.up,b-a);
                for(int i=0;i<=8;i++)
                {
                    float angle=i*Mathf.PI/4;
                    var dir=rot*new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                    int j=v.Count;
                    Add(a+dir*start,i/8f,0);Add(b+dir*end,i/8f,1);
                    if(i>0) faces[0].AddRange(new[]{j-2,j,j+1,j+1,j-1,j-2});
                }
            }
            var fork=new Vector3(.12f,1.6f,0);
            Branch(Vector3.zero,fork,.23f,.135f);
            Branch(fork,new Vector3(0,4.55f,0),.15f,.04f);
            for(int i=0;i<17;i++)
            {
                float a=i*2.4f+Next(-.35f,.35f);
                var outwards=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                var basePoint=Vector3.Lerp(fork,new Vector3(0,4.35f,0),i/17f);
                var elbow=basePoint+outwards*Next(.47f,.93f)+Vector3.up*.64f;
                Branch(basePoint,elbow,.087f,.055f);
                for(int j=-1;j<=1;j++)
                {
                    Vector3 end=elbow+Quaternion.Euler(0,j*42,0)*outwards*Next(.55f,1.36f)*(1-i*.035f)
                        +Vector3.up*Next(.25f,.87f+variation*.14f);
                    Branch(elbow,end,.047f,.012f);
                    for(int k=0;k<98;k++)
                    {
                        var offset=Quaternion.Euler(Next(-80,80),Next(0,360),0)*Vector3.forward*Next(.09f,.98f);
                        offset.y*=.72f;
                        var p=end+offset;
                        var q=Quaternion.Euler(Next(-52,42),Next(0,360),Next(-60,60));
                        var tip=q*Vector3.forward*Next(.19f,.34f);
                        var width=q*Vector3.right*Next(.046f,.094f);
                        var mid=p+tip*.47f;
                        int n=v.Count;
                        Add(p,0,0);Add(mid-width,.2f,.52f);Add(mid+Vector3.up*.026f,.5f,.51f);
                        Add(mid+width,.8f,.52f);Add(p+tip,1,1);
                        faces[1+Mathf.Clamp((int)(offset.y*2+Next(.3f,2.4f)),0,2)].AddRange(
                            new[]{n,n+1,n+2,n+2,n+1,n+4,n,n+2,n+3,n+3,n+2,n+4});
                    }
                }
            }
            var mesh=new Mesh{name="Pear crown "+variation};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.subMeshCount=4;
            for(int i=0;i<4;i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            return mesh;
        }
        void OnDestroy()
        {
            foreach(var m in trees) if(m) Destroy(m);
            foreach(var m in surfaces) if(m) Destroy(m);
        }
    }
}
