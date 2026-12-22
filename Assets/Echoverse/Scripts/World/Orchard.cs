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

        Texture2D leaf, peel;
        readonly Mesh[] harvest=new Mesh[3];
        readonly Mesh[] dormant=new Mesh[3], flowers=new Mesh[3];
        readonly List<(MeshFilter tree, MeshFilter crop, int variant)> plants=new();
        Material blossom;
        Material fruit;
        SeasonType? displayed;

        void LateUpdate()
        {
            var hub=WorldEngineHub.Instance;
            if(!hub || hub.Core==null || displayed==hub.Core.Season || !fruit) return;
            displayed=hub.Core.Season;
            fruit.color=displayed==SeasonType.Summer ? new Color32(156,177,66,255) : new Color32(239,178,57,255);
            bool bare=displayed==SeasonType.Winter;
            bool bloom=displayed==SeasonType.Spring;
            foreach(var (tree,crop,variant) in plants)
            {
                tree.sharedMesh=bare?dormant[variant]:trees[variant];
                tree.GetComponent<MeshRenderer>().sharedMaterials=bare?new[]{surfaces[0]}:surfaces;
                crop.sharedMesh=bloom?flowers[variant]:harvest[variant];
                var renderer=crop.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=bloom?blossom:fruit;
                renderer.enabled=!bare;
            }
        }

        // One mesh of hanging fruit per crown variant. Anchor each stem to a real twig.
        static Mesh Pears(List<Vector3> anchors,int variant)
        {
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new List<int>();
            var random=new System.Random(1750+variant);
            float[] radius={.002f,.002f,.013f,.021f,.034f,.038f,.033f,.019f,.001f};
            float[] drop={0,.028f,.035f,.059f,.083f,.099f,.117f,.129f,.126f};
            foreach(var anchor in anchors)
            {
                float scale=.8f+.47f*(float)random.NextDouble();
                var tilt=Quaternion.Euler((float)random.NextDouble()*22-11,random.Next(360),0);
                for(int j=0;j<drop.Length;j++)
                for(int i=0;i<=10;i++)
                {
                    float a=i*Mathf.PI*.2f;
                    int n=points.Count;
                    points.Add(anchor+tilt*new Vector3(Mathf.Sin(a)*radius[j],-drop[j],Mathf.Cos(a)*radius[j])*scale);
                    uv.Add(new Vector2(i*.1f,j/8f));
                    if(i>0 && j>0) triangles.AddRange(new[]{n-12,n-1,n,n,n-11,n-12});
                }
            }
            var mesh=new Mesh{name="Hanging pears "+variant};
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        // A shared cutout map keeps the fine serrations out of the vertex budget.
        static Texture2D LeafMap()
        {
            const int w=192, h=384;
            var map=new Texture2D(w,h,TextureFormat.RGBA32,true)
                {name="Pear leaf", wrapMode=TextureWrapMode.Clamp, anisoLevel=4};
            var pixels=new Color32[w*h];
            for(int j=0;j<h;j++)
            for(int i=0;i<w;i++)
            {
                float t=(j+.5f)/h;
                float x=(i+.5f)*2/w-1+.045f*Mathf.Sin(6*t);
                float a=Mathf.Abs(x);
                float blade=Mathf.Clamp01((t-.085f)/.91f);
                float edge=.95f*Mathf.Pow(Mathf.Sin(blade*3.14159f),.68f)*(1.2f-.52f*blade);
                edge*=.977f+.023f*Mathf.Sin(147*t+Mathf.Sign(x));
                float rib=Mathf.Abs(Mathf.Repeat((t-.23f*a-.055f*a*a)*8+.5f+(x>0?.25f:0),1)-.5f);
                float vein=Mathf.Max(Mathf.Clamp01(1-a*43),Mathf.Clamp01(1-rib*23)*(1-a));
                float grain=Mathf.PerlinNoise(i*.035f,j*.035f)*.22f+Mathf.PerlinNoise(i*.36f,j*.36f)*.08f;
                float shade=.62f+grain+.13f*a+.21f*vein;
                float alpha=a<edge || (a<.018f && t<.15f) ? 1:0;
                pixels[j*w+i]=new Color(shade,shade-.035f*vein,shade-.19f*vein,alpha);
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            return map;
        }

        static Mesh Blossoms(List<Vector3> anchors,int variant)
        {
            var points=new List<Vector3>();
            var triangles=new List<int>();
            var uv=new List<Vector2>();
            var rng=new System.Random(904+variant);
            foreach(var center in anchors)
            {
                var axis=Quaternion.Euler(rng.Next(-65,65),rng.Next(360),rng.Next(-45,45));
                for(int petal=0;petal<5;petal++)
                {
                    var q=axis*Quaternion.Euler(0,72*petal,0);
                    int n=points.Count;
                    points.Add(center);
                    uv.Add(Vector2.zero);
                    for(int i=0;i<=6;i++)
                    {
                        float a=(i-3)*.81f;
                        var rim=new Vector3(.011f*Mathf.Sin(a),.004f+.003f*Mathf.Cos(a),.015f+.012f*Mathf.Cos(a));
                        points.Add(center+q*rim);
                        uv.Add(Vector2.up);
                        if(i>0) triangles.AddRange(new[]{n,n+i,n+i+1});
                    }
                }
            }
            var mesh=new Mesh{name="Pear blossom "+variant};
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Grow(Texture2D bark)
        {
            surfaces[0]=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            surfaces[0].mainTexture=bark;
            surfaces[0].color=bark?Color.white:new Color32(92,71,51,255);
            leaf=LeafMap();
            blossom=new Material(surfaces[0]){mainTexture=null,color=new Color32(255,235,226,255)};
            blossom.SetFloat("_Cull",0);
            fruit=new Material(surfaces[0]);
            peel=new Texture2D(128,128,TextureFormat.RGBA32,true);
            var speckles=new System.Random(1823);
            for(int y=0;y<128;y++)
            for(int x=0;x<128;x++)
            {
                float blush=Mathf.Max(0,Mathf.Sin(x*Mathf.PI/64))*Mathf.SmoothStep(0,1,y/90f);
                float tone=.8f+.24f*Mathf.PerlinNoise(x*.13f,y*.12f);
                if(speckles.NextDouble()<.04) tone*=.51f;
                peel.SetPixel(x,y,y<18?new Color(.31f,.19f,.09f):new Color(tone,tone*(1-.51f*blush),tone*.82f));
            }
            peel.Apply(true,true);
            fruit.mainTexture=peel;
            fruit.SetFloat("_Smoothness",.34f);
            surfaces[0].SetFloat("_Smoothness",.16f);
            for(int i=0;i<3;i++)
            {
                trees[i]=Crown(i);
                var m=new Material(Shader.Find("Echoverse/RealisticFoliage"));
                m.SetColor("_BaseColor",new[]{new Color32(73,95,43,255),new Color32(114,130,56,255),new Color32(151,153,66,255)}[i]);
                m.SetTexture("_MainTex",leaf);
                m.SetFloat("_Cutoff",.43f);
                m.SetFloat("_IsDeciduous",1);
                m.SetFloat("_TipFlex",1);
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
            int variant=rng.Next(3);
            o.AddComponent<MeshFilter>().sharedMesh=trees[variant];
            var cluster=new GameObject("Seasonal pears");
            cluster.transform.SetParent(o.transform,false);
            cluster.AddComponent<MeshFilter>().sharedMesh=harvest[variant];
            var crop=cluster.AddComponent<MeshRenderer>();
            crop.sharedMaterial=fruit;
            crop.enabled=false;
            plants.Add((o.GetComponent<MeshFilter>(),cluster.GetComponent<MeshFilter>(),variant));
            o.AddComponent<MeshRenderer>().sharedMaterials=surfaces;
            var trunk=o.AddComponent<CapsuleCollider>();
            trunk.center=Vector3.up*1.15f;
            trunk.height=2.3f;
            trunk.radius=.16f;
        }

        Mesh Crown(int variation)
        {
            var anchors=new List<Vector3>();
            var buds=new List<Vector3>();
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
                    Add(a+dir*start,i/8f,0);Add(b+dir*end,i/8f,(b-a).magnitude/(6*start));
                    if(i>0) faces[0].AddRange(new[]{j-2,j,j+1,j+1,j-1,j-2});
                }
            }
            // Continuous multi-ring tapered trunk with root flare (eliminates horizontal fork seam)
            var fork=new Vector3(.12f,1.6f,0);
            Vector3[] trunkPts={
                new(0,0,0),
                new(.04f,.55f,.01f),
                new(.09f,1.15f,.01f),
                fork,
                new(.10f,2.35f,-.01f),
                new(.05f,3.35f,-.01f),
                new(0,4.55f,0)
            };
            float[] trunkRadii={.27f,.205f,.168f,.145f,.118f,.082f,.040f};
            for(int seg=0;seg<trunkPts.Length-1;seg++)
                Branch(trunkPts[seg],trunkPts[seg+1],trunkRadii[seg],trunkRadii[seg+1]);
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
                    for(int k=0;k<14;k++)
                    {
                        var offset=Quaternion.Euler(Next(-80,65),Next(0,360),0)*Vector3.forward*Next(.32f,.96f);
                        var bud=Vector3.Lerp(elbow,end,Next(.64f,1));
                        Branch(bud,bud+offset,.008f,.0018f);
                        if(k%2==0) buds.Add(bud+offset);
                        if(k==(i+variation)%14 || (j==1 && k==(i+6)%14))
                            anchors.Add(bud+offset*.72f);
                        for(int l=0;l<8;l++)
                        {
                            var p=bud+offset*(.3f+.1f*l);
                            var q=Quaternion.Euler(Next(-45,48),k*137+l*152,Next(-58,58));
                            float length=Next(.089f,.168f);
                            var tip=q*Vector3.forward*length;
                            var width=q*Vector3.right*(length*Next(.26f,.38f));
                            var fold=q*Vector3.up*(length*.087f);
                            tip-=Vector3.up*(length*length*1.27f);
                            int n=v.Count;
                            Add(p-width,0,0);Add(p,.5f,0);Add(p+width,1,0);
                            Add(p+tip-width-fold,0,1);Add(p+tip,.5f,1);Add(p+tip+width-fold,1,1);
                            faces[1+Mathf.Clamp((int)(offset.y*2+Next(.3f,2.4f)),0,2)].AddRange(
                                new[]{n,n+3,n+1,n+1,n+3,n+4,n+1,n+4,n+2,n+2,n+4,n+5});
                        }
                    }
                }
            }
            flowers[variation]=Blossoms(buds,variation);
            var winter=new Mesh{name="Dormant pear "+variation};
            winter.SetVertices(v);
            winter.SetUVs(0,uv);
            winter.SetTriangles(faces[0],0);
            winter.RecalculateNormals();
            winter.RecalculateTangents();
            dormant[variation]=winter;
            harvest[variation]=Pears(anchors,variation);
            var mesh=new Mesh{name="Pear crown "+variation};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.subMeshCount=4;
            for(int i=0;i<4;i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            return mesh;
        }
        void OnDestroy()
        {
            if(leaf) Destroy(leaf);
            if(peel) Destroy(peel);
            if(fruit) Destroy(fruit);
            if(blossom) Destroy(blossom);
            foreach(var m in flowers) if(m) Destroy(m);
            foreach(var m in dormant) if(m) Destroy(m);
            foreach(var m in harvest) if(m) Destroy(m);
            foreach(var m in trees) if(m) Destroy(m);
            foreach(var m in surfaces) if(m) Destroy(m);
        }
    }
}
