using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    // Local coordinates are in metres for the two Quaternius house meshes.
    // Keep the authored shell, latches, door pivots, lights and colliders intact.
    public sealed class CottageWorkshop : MonoBehaviour
    {
        readonly List<Object> owned=new();
        readonly Dictionary<Mesh,Mesh> shells=new();
        readonly List<Material> panes=new();
        readonly List<Light> entrances=new();
        Material wood,stone,iron,garden,lampGlass,wallStone,linen;
        LivingValley valley;
        public int Homes {get;private set;}

        Material Finish(Material source,Color32 tint,float smooth=.19f)
        {
            var m=source?new Material(source):new Material(Shader.Find("Universal Render Pipeline/Lit"));
            owned.Add(m);
            m.SetColor("_BaseColor",tint);
            if(m.HasProperty("_Tiling")) m.SetVector("_Tiling",Vector4.one);
            if(source==valley.joinery && source) m.SetFloat("_UseTriplanar",0);
            if(m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",smooth);
            return m;
        }

        public void Dress(LivingValley assets)
        {
            valley=assets;
            lampGlass=Finish(null,new Color32(115,109,86,255),.43f);
            lampGlass.EnableKeyword("_EMISSION");
            if(!assets.joinery || !assets.limewash || !assets.masonry) return;
            wood=Finish(assets.joinery,new Color32(171,146,123,255));
            stone=Finish(assets.masonry,new Color32(185,181,167,255));
            stone.SetFloat("_TriplanarScale",.12f);
            linen=Finish(null,new Color32(182,159,121,255),.09f);
            linen.SetFloat("_Cull",0);
            iron=Finish(null,new Color32(54,48,43,255),.34f);
            iron.SetFloat("_Metallic",.65f);
            foreach(var filter in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if(filter.name!="House_1" && filter.name!="House_2") continue;
                var root=filter.transform.parent;
                while(root && !root.Find("StoneFoundationPlinth")) root=root.parent;
                if(!root || !filter.sharedMesh || filter.sharedMesh.subMeshCount!=9) continue;
                DressHome(filter,root);
            }
        }

        void DressHome(MeshFilter f,Transform root)
        {
            bool deep=f.name=="House_2";
            int variant=Mathf.Abs(Mathf.RoundToInt(root.position.x*7+root.position.z*3))%4;
            var paint=Finish(valley.joinery,new Color32[]{new(68,172,192,255),new(198,86,66,255),
                new(91,158,102,255),new(98,147,192,255)}[variant]);
            var plaster=Finish(valley.limewash,new Color32[]{new(222,217,195,255),new(224,201,166,255),
                new(211,211,194,255),new(205,190,167,255)}[variant]);
            var glass=Finish(null,new Color32(255,255,255,255),.62f);
            var drapes=new Texture2D(256,192,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            owned.Add(drapes);
            for(int y=0;y<192;y++)
            for(int i=0;i<256;i++)
            {
                float v=y/191f;
                Color shade=Color.Lerp(new Color(.105f,.094f,.079f),new Color(.31f,.39f,.45f),v);
                drapes.SetPixel(i,y,shade);
            }
            drapes.Apply(true,true);
            glass.mainTexture=drapes;
            // A soft vertical falloff avoids a single flat colour behind every pane.
            var light=new Texture2D(32,32,TextureFormat.RGBA32,true,true){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<32;y++)
                for(int u=0;u<32;u++)
                {
                    float glow=.11f+.84f*Mathf.Exp(-((u-9-4*variant)*(u-9-4*variant)+(y-8)*(y-8))*.0045f);
                    light.SetPixel(u,y,new Color(glow,glow,glow,1));
                }
            light.Apply(true,true);
            owned.Add(light);
            glass.SetTexture("_EmissionMap",light);
            glass.EnableKeyword("_EMISSION");
            panes.Add(glass);
            var renderer=f.GetComponent<MeshRenderer>();
            var mats=renderer.sharedMaterials;
            var foundation=root.Find("StoneFoundationPlinth").GetComponent<MeshRenderer>();
            if(!wallStone)
            {
                var brick=System.Array.Find(mats,m=>m && m.name.Contains("Bricks105"));
                wallStone=Finish(brick?brick:foundation.sharedMaterial,new Color32(171,159,142,255));
                wallStone.SetFloat("_UseTriplanar",0);
                wallStone.SetFloat("_BumpScale",.85f);
            }
            for(int i=0;i<mats.Length;i++)
            {
                if(i==2) mats[i]=plaster;
                else if(mats[i] && mats[i].name.Contains("Planks040")) mats[i]=wood;
                else if(i==4) mats[i]=glass;
                else if((i==7 || i==8) && f.sharedMesh.isReadable) mats[i]=wallStone;
            }
            renderer.sharedMaterials=mats;
            var source=f.sharedMesh;
            if(source.isReadable)
            {
                if(!shells.TryGetValue(source,out var copy))
                {
                    copy=Instantiate(source);
                    copy.name=source.name+" metrical UV";
                    owned.Add(copy);
                    var pts=source.vertices;
                    var normals=source.normals;
                    var uv=new Vector2[pts.Length];
                    var local=root.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    for(int i=0;i<pts.Length;i++)
                    {
                        var p=local.MultiplyPoint3x4(pts[i]);
                        var n=local.MultiplyVector(normals[i]).normalized;
                        float along=Mathf.Abs(n.x)>Mathf.Abs(n.z)?p.z:p.x;
                        uv[i]=Mathf.Abs(n.y)>.76f?new Vector2(p.x,p.z)*.55f:new Vector2(p.y,along)*.55f;
                    }
                    // Keep brick courses level and independent of the paving below.
                    foreach(int slot in new[]{7,8})
                    foreach(int i in source.GetTriangles(slot))
                    {
                        var p=local.MultiplyPoint3x4(pts[i]);
                        var n=local.MultiplyVector(normals[i]).normalized;
                        float u=(Mathf.Abs(n.x)>Mathf.Abs(n.z)?p.z:p.x)*.12f;
                        float v=p.y*.199f;
                        uv[i]=new Vector2(u*2.75f,v*3.32f);
                    }
                    // Run roof courses horizontally along the ridge.
                    foreach(int i in source.GetTriangles(5))
                    {
                        var p=local.MultiplyPoint3x4(pts[i]);
                        uv[i]=new Vector2(p.z,p.y*1.24f)*.21f;
                    }
                    copy.uv=uv;
                    copy.RecalculateTangents();
                    shells.Add(source,copy);
                }
                f.sharedMesh=copy;
            }
            var plinth=root.Find("StoneFoundationPlinth");
            plinth.GetComponent<MeshRenderer>().sharedMaterial=stone;
            float unit=plinth.localScale.x/(deep?4.9f:4.736f);
            var frame=new Joinery();
            float wall=deep?2.93f:2.03f;
            float x=deep?-.09f:0;
            Bay(frame,x,wall,variant);
            if(variant%2==0) Plant(frame,new Vector3(x,2.89f,wall+.60f),variant,
                Mathf.RoundToInt(root.position.x*101+root.position.z*73));
            var pivot=root.Find("IntegratedDoorPivot");
            if(pivot)
            {
                float front=pivot.localPosition.z;
                Porch(frame,front,wall);
                var leaf=pivot.Find("DoorLeaf");
                if(leaf)
                {
                    leaf.GetComponent<MeshRenderer>().sharedMaterial=wood;
                    var door=new Joinery();
                    for(int i=0;i<7;i++)
                        door.Box(1,new(.08f+i*.157f,1.05f,.131f),new(.151f,2.08f,.027f));
                    foreach(float y in new[]{.26f,1.82f})
                    {
                        door.Box(2,new(.27f,y,.158f),new(.54f,.064f,.024f));
                        for(int i=0;i<3;i++)
                            door.Box(2,new(.06f+.19f*i,y,.178f),new(.029f,.031f,.022f));
                    }
                    door.Box(2,new(.94f,1.05f,.15f),new(.15f,.31f,.025f));
                    door.Box(2,new(.94f,1.13f,.198f),new(.048f,.041f,.094f));
                    door.Pull(new(.94f,1.065f,.233f));
                    Install(door,pivot,"Strap hinges",1,paint,glass);
                }
            }
            var lamp=root.Find("InteriorWarmLight");
            if(lamp && lamp.TryGetComponent<Light>(out var sourceLight))
            {
                // A projecting bracket keeps the flame clear of the lintel and opening leaf.
                Vector3 center=new(.73f,1.83f,pivot?pivot.localPosition.z+.47f:wall+.48f);
                frame.Box(2,center+new Vector3(0,.237f,-.15f),new(.044f,.046f,.43f));
                frame.Box(2,center+Vector3.up*.186f,new(.021f,.116f,.021f));
                var globe=new Joinery();
                globe.Box(0,center,new(.148f,.231f,.148f));
                Install(globe,root,"Lantern glass",unit,paint,glass,true);
                for(int s=-1;s<=1;s+=2)
                {
                    frame.Box(2,center+Vector3.up*(s*.135f),new(.203f,.045f,.203f));
                    for(int t=-1;t<=1;t+=2)
                        frame.Box(2,center+new Vector3(.076f*s,0,.076f*t),new(.015f,.25f,.015f));
                }
                lamp.localPosition=(center+Vector3.forward*.22f)*unit;
                sourceLight.color=new Color(1,.68f,.35f);
                sourceLight.range=4.6f;
                sourceLight.intensity=3.4f;
                sourceLight.shadows=LightShadows.None;
                entrances.Add(sourceLight);
            }
            Install(frame,root,"Glazed bay",unit,paint,glass);
            Homes++;
        }

        void Install(Joinery parts,Transform parent,string label,float scale,Material paint,Material glass,bool lantern=false)
        {
            var go=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.transform.localScale=Vector3.one*scale;
            var mesh=parts.Build(label,lantern);
            owned.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials=lantern?new[]{lampGlass}:parts.door?
                new[]{wood,paint,iron}:parts.planted?new[]{wood,paint,iron,glass,stone,linen,garden}:new[]{wood,paint,iron,glass,stone,linen};
        }

        void Update()
        {
            var hub=WorldEngineHub.Instance;
            if(!hub || hub.Core==null) return;
            float hour=hub.Core.TimeOfDayHours;
            bool lit=hub.Core.VillageLightsOn;
            if(lampGlass) lampGlass.SetColor("_EmissionColor",lit?new Color(1.6f,.68f,.17f):Color.black);
            foreach(var light in entrances)
                if(light && light.enabled!=lit) light.enabled=lit;
            for(int i=0;i<panes.Count;i++)
            {
                float evening=Mathf.InverseLerp(17.6f+i%4*.31f,19.4f+i%4*.31f,hour);
                float dawn=1-Mathf.InverseLerp(5.4f,7.1f,hour);
                float brightness=lit?Mathf.Max(.24f,Mathf.Max(evening,dawn)):0;
                panes[i].SetColor("_EmissionColor",new Color(1,.48f,.16f)*brightness*(.72f+.19f*(i%3)));
            }
        }

        void OnDestroy(){foreach(var o in owned) if(o) Destroy(o);}

        static void Porch(Joinery p,float z,float wall)
        {
            float depth=z-wall+.38f;
            for(int s=-1;s<=1;s+=2)
            {
                p.Box(4,new(s*.72f,1.04f,z+.1f-depth*.5f),new(.276f,2.1f,depth));
                p.Box(0,new(s*.633f,1.1f,z+.12f),new(.148f,2.2f,.17f));
                p.Box(4,new(s*.66f,.26f,z+.145f),new(.225f,.41f,.25f));
            }
            p.Box(0,new(0,2.28f,z-.14f),new(1.77f,.16f,.76f));
            p.Box(4,new(0,.06f,z+.12f),new(1.79f,.24f,.73f));
            p.Box(4,new(0,-.018f,z+.58f),new(1.95f,.23f,.36f));
        }

        static void Bay(Joinery p,float x,float z,int variant)
        {
            var c=new Vector3(x,3.38f,z+.36f);
            void Part(int m,float u,float y,float d,float w,float h,float t,float tilt=0)
                =>p.Box(m,c+new Vector3(u,y,d),new Vector3(w,h,t),tilt);
            Part(0,0,0,-.314f,1.72f,1.42f,.14f);
            Part(3,0,0,-.225f,1.54f,1.25f,.037f);
            p.Curtains(c,variant);
            for(int s=-1;s<=1;s+=2)
            {
                Part(0,s*.775f,0,-.038f,.1f,1.43f,.438f);
                Part(0,0,s*.65f,-.039f,1.6f,.106f,.438f);
                if(variant!=2) Part(0,s*.367f,0,.104f,.029f,1.22f,.055f);
                if(variant!=0 || s>0) Part(0,0,s*.203f,.108f,1.49f,.03f,.06f);
                for(int j=0;j<4;j++) Part(1,s*(.91f+j*.119f),0,.032f,.114f,1.34f,.07f);
                foreach(float y in new[]{-.47f,.47f})
                {
                    Part(0,s*1.09f,y,.08f,.5f,.068f,.052f);
                    Part(2,s*.97f,y,.116f,.26f,.037f,.025f);
                }
                Part(0,s*.63f,-.847f,-.04f,.13f,.33f,.45f);
                Part(0,s*.63f,-.99f,-.11f,.135f,.16f,.39f);
            }
            Part(0,0,0,.115f,.084f,1.29f,.113f);
            Part(4,0,-.721f,-.045f,1.96f,.102f,.62f);
            for(int i=0;i<3;i++)
                Part(2,0,.885f-.061f*i,-.268f+.247f*i,2.07f,.046f,.29f,14);
            Part(0,0,.69f,.267f,2.09f,.11f,.074f);
            if(variant%2==0)
                {
                    Part(1,0,-.58f,.24f,1.58f,.18f,.18f);
                    Part(0,0,-.495f,.24f,1.62f,.031f,.21f);
                    for(int s=-1;s<=1;s+=2) Part(2,s*.55f,-.56f,.334f,.034f,.22f,.021f);
                }
        }

        // One colour strip and one submesh per planted window, no per-flower objects.
        void Plant(Joinery p,Vector3 origin,int variant,int seed)
        {
            if(!garden)
            {
                garden=Finish(null,new Color32(255,255,255,255),.12f);
                garden.SetFloat("_Cull",0);
                var palette=new Texture2D(8,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                palette.SetPixels32(new Color32[]{new(44,72,32,255),new(73,107,43,255),
                    new(116,142,61,255),new(151,36,36,255),new(229,67,48,255),
                    new(244,194,76,255),new(245,223,173,255),new(180,87,67,255)});
                palette.Apply(false,true);
                owned.Add(palette);
                garden.mainTexture=palette;
            }
            var rng=new System.Random(seed);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            for(int i=0;i<24;i++)
            {
                var basePoint=origin+new Vector3(R(-.72f,.72f),0,R(-.05f,.06f));
                var tip=basePoint+new Vector3(R(-.085f,.085f),R(.12f,.36f),R(.03f,.14f));
                p.Blade(basePoint,tip,Vector3.right*.006f,0);
                for(int j=0;j<7;j++)
                {
                    var start=Vector3.Lerp(basePoint,tip,R(.09f,.78f));
                    var direction=new Vector3(R(-1,1),R(-.85f,.56f),R(.18f,.9f)).normalized;
                    var width=Vector3.Cross(direction,Vector3.forward).normalized*R(.024f,.058f);
                    var mid=start+direction*.074f+Vector3.up*.025f;
                    p.Blade(start,mid,mid+direction*.086f-Vector3.up*.067f,width,rng.Next(3));
                }
                for(int j=0;j<5;j++)
                {
                    var center=tip+new Vector3(R(-.046f,.046f),R(-.039f,.037f),R(-.025f,.025f));
                    int tint=variant==0?rng.Next(3,5):rng.Next(5,7);
                    for(int k=0;k<5;k++)
                    {
                        float a=k*1.257f+j;
                        var ray=new Vector3(Mathf.Sin(a),Mathf.Cos(a),R(-.32f,.35f));
                        p.Blade(center,center+ray*.021f,center+ray*.03f+Vector3.forward*.007f,
                            new Vector3(ray.y,-ray.x,0)*.014f,tint);
                    }
                }
            }
        }

        // Batch trim into a mesh per moving part. UVs follow the long axis of each board.
        sealed class Joinery
        {
            readonly List<Vector3> vertices=new();
            readonly List<Vector2> uv=new();
            readonly List<int>[] triangles={new(),new(),new(),new(),new(),new(),new()};
            public bool planted=>triangles[6].Count>0;
            public void Blade(Vector3 a,Vector3 b,Vector3 width,int tint)
                =>Blade(a,(a+b)*.5f,b,width,tint);
            public void Blade(Vector3 a,Vector3 mid,Vector3 b,Vector3 width,int tint)
            {
                int n=vertices.Count;
                vertices.Add(a);vertices.Add(mid-width);vertices.Add(b);vertices.Add(mid+width);
                for(int i=0;i<4;i++) uv.Add(new Vector2((tint+.5f)/8,.5f));
                triangles[6].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            public bool door=>triangles[4].Count==0;
            public void Curtains(Vector3 center,int variant)
            {
                foreach(int side in new[]{-1,1})
                for(int j=0;j<=16;j++)
                for(int i=0;i<=32;i++)
                {
                    float v=j/16f,u=i/32f;
                    float pull=(v-.34f)*(v-.34f);
                    float width=.21f+.035f*variant+.49f*pull;
                    float fold=Mathf.Sin(u*25.13f+.65f*v);
                    int k=vertices.Count;
                    vertices.Add(center+new Vector3(side*(.748f-u*width),
                        1.23f*v-.615f,-.099f+fold*.018f-.045f*pull));
                    uv.Add(new Vector2(u,v));
                    if(i==0||j==0) continue;
                    int a=side<0?k-33:k-1,b=side<0?k-1:k-33;
                    triangles[5].AddRange(new[]{k-34,a,k,k,b,k-34});
                }
            }
            public void Pull(Vector3 center)
            {
                const int sections=24, sides=8;
                int start=vertices.Count;
                for(int i=0;i<sections;i++)
                {
                    float angle=2*Mathf.PI*i/sections;
                    var radial=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                    for(int j=0;j<sides;j++)
                    {
                        float a=2*Mathf.PI*j/sides;
                        vertices.Add(center+radial*(.068f+.011f*Mathf.Cos(a))+Vector3.forward*(.011f*Mathf.Sin(a)));
                        uv.Add(new Vector2(i/(float)sections,j/(float)sides));
                        int k=start+i*sides, next=start+(i+1)%sections*sides;
                        int t=(j+1)%sides;
                        triangles[2].AddRange(new[]{k+j,next+j,next+t,k+j,next+t,k+t});
                    }
                }
            }
            public void Box(int slot,Vector3 center,Vector3 size,float pitch=0)
            {
                var rot=Quaternion.Euler(pitch,0,0);
                var x=rot*Vector3.right*size.x;
                var y=rot*Vector3.up*size.y;
                var z=rot*Vector3.forward*size.z;
                void Face(Vector3 offset,Vector3 a,Vector3 b)
                {
                    int n=vertices.Count;
                    var start=center+(offset-a-b)*.5f;
                    vertices.Add(start); vertices.Add(start+a); vertices.Add(start+b); vertices.Add(start+a+b);
                    float u=a.magnitude*.65f,v=b.magnitude*.65f;
                    Vector2 p=slot==3?Vector2.zero:new Vector2(center.y*.47f,center.x*.53f);
                    Vector2 l=(u>=v?Vector2.right:Vector2.up)*u;
                    Vector2 h=(u>=v?Vector2.up:Vector2.right)*v;
                    if(slot==3){l=Vector2.right;h=Vector2.up;}
                    uv.Add(p);uv.Add(p+l);uv.Add(p+h);uv.Add(p+l+h);
                    triangles[slot].AddRange(new[]{n,n+1,n+2,n+2,n+1,n+3});
                }
                Face(z,x,y); Face(-z,-x,y); Face(x,y,z); Face(-x,-y,z); Face(y,z,x); Face(-y,-z,x);
            }
            public Mesh Build(string label,bool lantern=false)
            {
                var m=new Mesh{name=label};
                m.SetVertices(vertices);m.SetUVs(0,uv);
                m.subMeshCount=lantern?1:door?3:planted?7:6;
                for(int i=0;i<m.subMeshCount;i++) m.SetTriangles(triangles[i],i);
                m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
                return m;
            }
        }
    }
}
