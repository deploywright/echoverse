using System.Collections.Generic;
using UnityEngine;
using Echoverse.Exploration;

namespace Echoverse.World
{
    // Tapered, double sided locks following the same bind poses as the chestnut.
    public sealed class ChestnutGroom : MonoBehaviour
    {
        Mesh hair,coat;
        Material cornea;
        Texture2D iris;

        // The two eyeballs occupy tiny islands in the original coat atlas.
        // Give them independent UVs without altering the horse's bone weights.
        void FitEyes(SkinnedMeshRenderer body)
        {
            var mesh=body.sharedMesh;
            if(mesh.vertexCount!=13495 || mesh.subMeshCount!=1) return;
            var uv=mesh.uv;
            var vertices=mesh.vertices;
            var eyes=new bool[uv.Length];
            for(int i=0;i<uv.Length;i++)
            {
                var p=vertices[i];
                float u=p.x>0?.937f:.180f;
                if(Mathf.Abs(uv[i].x-u)>.004f || Mathf.Abs(uv[i].y-.939f)>.005f ||
                    Mathf.Abs(p.y-1.758f)>.03f || Mathf.Abs(p.z-1.35f)>.03f) continue;
                eyes[i]=true;
                uv[i]=new Vector2(.5f+(p.z-1.350f)/.043f,.5f+(p.y-1.757f)/.043f);
            }
            var surface=new List<int>();
            var sockets=new List<int>();
            var indices=mesh.triangles;
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                var slot=eyes[a]&&eyes[b]&&eyes[c]?sockets:surface;
                slot.Add(a);slot.Add(b);slot.Add(c);
            }
            if(sockets.Count<90) return;
            coat=Instantiate(mesh);
            coat.name="Bay with separate corneas";
            // Taper the solid switch inside its animated outer hair. The imported
            // bay extends its tail along negative Z in bind space.
            for(int i=0;i<vertices.Length;i++)
            {
                var p=vertices[i];
                if(p.z>-.82f || p.y<1.18f || Mathf.Abs(p.x)>.15f) continue;
                float u=Mathf.InverseLerp(-.82f,-1.74f,p.z);
                float width=1-.91f*Mathf.SmoothStep(0,1,u);
                p.x*=width;
                p.y=Mathf.Lerp(1.39f,p.y,width);
                p.z+=.115f*u*u;
                vertices[i]=p;
            }
            coat.vertices=vertices;
            coat.SetUVs(3,new List<Vector3>(vertices));
            coat.uv=uv;
            coat.subMeshCount=2;
            coat.SetTriangles(surface,0);
            coat.SetTriangles(sockets,1);
            iris=new Texture2D(128,128,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            for(int j=0;j<128;j++)
            for(int i=0;i<128;i++)
            {
                float x=(i-64)/64f,y=(j-64)/64f;
                float r=Mathf.Sqrt(x*x+y*y);
                float angle=Mathf.Atan2(y,x);
                float fleck=.45f+.28f*Mathf.Sin(78*angle+r*5)+.14f*Mathf.Cos(131*angle);
                Color pixel=Color.Lerp(new Color(.085f,.042f,.02f),new Color(.32f,.174f,.087f),fleck);
                if(x*x*2.7f+y*y*18<1 || r>.68f) pixel=new Color(.043f,.032f,.03f);
                pixel+=new Color(.085f,.115f,.14f)*Mathf.SmoothStep(0,1,y*5+.25f);
                if((x-.12f)*(x-.12f)+(y-.25f)*(y-.25f)<.006f) pixel=new Color(.95f,.96f,1);
                pixel.a=1;
                iris.SetPixel(i,j,pixel);
            }
            iris.Apply(true,true);
            cornea=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Amber cornea",mainTexture=iris};
            cornea.SetFloat("_Smoothness",.88f);
            cornea.SetTexture("_EmissionMap",iris);
            cornea.SetColor("_EmissionColor",Color.white*.05f);
            cornea.EnableKeyword("_EMISSION");
            body.sharedMesh=coat;
            body.sharedMaterials=new[]{body.sharedMaterial,cornea};
            var markings=new MaterialPropertyBlock();
            body.GetPropertyBlock(markings,0);
            markings.SetFloat("_BayMarkings",1);
            body.SetPropertyBlock(markings,0);
        }
        PlayerCharacterController rider;
        Transform nose, horse;
        readonly Transform[] hands=new Transform[2];
        readonly LineRenderer[] reins=new LineRenderer[2];
        Material dark, warm;
        RidingTack tack;
        LineRenderer bight;
        SkinnedMeshRenderer gloves;
        int curl = -1;
        bool holding;

        void SetGrip(bool mounted)
        {
            if (mounted == holding) return;
            if (mounted)
            {
                gloves = rider.visualRoot.GetComponentInChildren<SkinnedMeshRenderer>();
                curl = gloves && gloves.sharedMesh ? gloves.sharedMesh.GetBlendShapeIndex("OarGrip") : -1;
            }
            // Release once. Rowing owns this same finger pose after dismount.
            if (gloves && curl >= 0 && !rider.IsBoating) gloves.SetBlendShapeWeight(curl, mounted ? 100 : 0);
            holding = mounted;
        }

        void Start()
        {
            var horse=FindFirstObjectByType<HorseController>();
            if (!horse) return;
            var body=horse.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!body || !body.sharedMesh.isReadable) return;
            FitEyes(body);
            var bones=body.bones;
            int Bone(string key)=>System.Array.FindIndex(bones,b=>b.name==key);
            int[] neck={Bone("spine_3"),Bone("spine_4"),Bone("spine_5"),Bone("spine_6"),Bone("head")};
            int[] tail={Bone("tail_1"),Bone("tail_2"),Bone("tail_3"),Bone("tail_4"),Bone("tail_leaf")};
            if (System.Array.Exists(neck,i=>i<0)||System.Array.Exists(tail,i=>i<0)) return;

            var v=new List<Vector3>();
            var w=new List<BoneWeight>();
            var uv=new List<Vector2>();
            var faces=new[]{new List<int>(),new List<int>()};
            var random=new System.Random(1810);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            BoneWeight Weights(int[] chain,float key)
            {
                key=Mathf.Clamp(key,0,4);
                int i=Mathf.Min(3,(int)key);
                return new BoneWeight {boneIndex0=chain[i],boneIndex1=chain[i+1],weight0=1-(key-i),weight1=key-i};
            }
            for(int lockId=0;lockId<1200;lockId++)
            {
                bool mane=lockId<580;
                float d=R(0,1), z=.36f+d*.67f;
                float side=random.NextDouble()<.76?1:-1;
                float len=R(.19f,.39f), radius=R(.026f,.081f), angle=R(0,6.28f);
                float thickness=R(.0018f,.007f);
                float reach=R(.81f,1.13f);
                float spread=R(.163f,.198f)-.031f*d;
                float drift=R(.065f,.19f);
                float lift=R(.038f,.075f);
                var triangles=faces[random.Next(5)==0?1:0];
                for(int j=0;j<=8;j++)
                {
                    float t=j/8f;
                    Vector3 p,axis;
                    BoneWeight bw;
                    if(lockId>=1060)
                    {
                        // A swept forelock rooted between the ears. Follow the skull
                        // instead of inheriting the flick of either ear.
                        float u=t*reach;
                        float across=Mathf.Sin(angle);
                        float x=.029f*across+u*(.022f+.016f*across)+.009f*Mathf.Sin(6*u+angle);
                        float y=1.929f+lift*Mathf.Sin(3.6f*u)-.071f*u*u;
                        float front=1.052f+.286f*Mathf.Sin(u*1.45f)+.013f*across;
                        p=new Vector3(x,y,front);
                        axis=new Vector3(1,.22f*across,.15f);
                        bw=Weights(neck,4);
                    }
                    else if(mane)
                    {
                        float root=1.50f+.53f*d-.087f*d*d;
                        // Follow the narrower poll closely before fanning over the shoulder.
                        float poll=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,1,d));
                        float fan=spread*(1-.29f*poll)*Mathf.Sin(t*(1.93f-.38f*poll));
                        p=new Vector3(side*(fan+.009f*t*Mathf.Sin(t*10+angle)),
                            root+lift*(1-.63f*poll)*Mathf.Sin(t*4)-len*t*t-.036f*t*poll,z-t*drift+.016f*t*Mathf.Sin(t*9+angle));
                        axis=Vector3.forward;
                        bw=Weights(neck,d*3.54f+.22f);
                    }
                    else
                    {
                        float u=t*reach;
                        float span=radius*(.6f+.85f*Mathf.Sin(t*2.65f))+.011f*t*Mathf.Sin(t*11+angle);
                        p=new Vector3(span*Mathf.Cos(angle+t*.52f),1.39f+span*Mathf.Sin(angle+t*.52f),-.72f-u);
                        axis=new Vector3(-Mathf.Sin(angle+t*.52f),Mathf.Cos(angle+t*.52f),0);
                        bw=Weights(tail,(u+.08f)*3.43f);
                    }
                    int n=v.Count;
                    var width=axis*thickness*(1-.98f*t);
                    v.Add(p-width);v.Add(p+width);
                    uv.Add(new Vector2(0,t));uv.Add(new Vector2(1,t));
                    w.Add(bw);w.Add(bw);
                    if(j>0) triangles.AddRange(new[]{n-2,n,n+1,n-2,n+1,n-1});
                }
            }
            hair=new Mesh{name="Bay mane and switch",bindposes=body.sharedMesh.bindposes};
            hair.SetVertices(v);hair.SetUVs(0,uv);hair.boneWeights=w.ToArray();
            hair.subMeshCount=2;
            hair.SetTriangles(faces[0],0);hair.SetTriangles(faces[1],1);
            hair.RecalculateNormals();hair.RecalculateBounds();
            var obj=new GameObject("Winter mane");
            obj.transform.SetParent(body.transform,false);
            var strands=obj.AddComponent<SkinnedMeshRenderer>();
            strands.sharedMesh=hair;
            strands.rootBone=body.rootBone;
            strands.bones=bones;
            strands.localBounds=body.localBounds;
            dark=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            dark.SetFloat("_Cull",0);
            dark.SetFloat("_Smoothness",.29f);
            dark.color=new Color32(40,27,20,255);
            warm=new Material(dark){color=new Color32(82,51,31,255)};
            strands.sharedMaterials=new[]{dark,warm};
            this.horse=horse.transform;
            rider=FindFirstObjectByType<PlayerCharacterController>();
            int muzzle=Bone("mouth");
            if (!rider || muzzle<0) return;
            nose=bones[muzzle];
            int bridge=Bone("nose");
            if(bridge>=0) tack=new RidingTack(this.horse,bones[neck[4]],bones[bridge],rider,body);
            var skeleton=rider.visualRoot.GetComponentsInChildren<Transform>();
            for(int i=0;i<2;i++)
            {
                hands[i]=System.Array.Find(skeleton,t=>t.name==(i==0?"LeftHand":"RightHand"));
                var strap=new GameObject("Bridle strap").AddComponent<LineRenderer>();
                strap.transform.SetParent(obj.transform,false);
                strap.positionCount=13;
                strap.widthMultiplier=.016f;
                strap.numCornerVertices=2;
                strap.sharedMaterial=dark;
                strap.useWorldSpace=true;
                strap.enabled=false;
                reins[i]=strap;
                if (i==0)
                {
                    bight=Instantiate(strap,strap.transform.parent);
                    bight.name="Loose rein between hands";
                    bight.positionCount=19;
                    bight.widthMultiplier=.013f;
                }
            }
        }

        void LateUpdate()
        {
            if(!rider||!nose||!horse) return;
            SetGrip(rider.IsMounted);
            tack?.Pose();
            for(int i=0;i<2;i++)
            {
                if(!hands[i]||!reins[i]) continue;
                var strap=reins[i];
                strap.enabled=rider.IsMounted;
                if(!strap.enabled) continue;
                float sign=i==0?-1:1;
                Vector3 start=tack!=null?tack.Bit(i):nose.position+horse.right*(sign*.098f);
                // Centre of the curled fingers in ValleyTailor hand space (centimetres).
                Vector3 end = curl >= 0 ? hands[i].TransformPoint(new Vector3(sign*2.4f,10,-3.2f))
                    : hands[i].position+horse.forward*.062f;
                for(int j=0;j<strap.positionCount;j++)
                {
                    float u=j/12f;
                    var p=Vector3.Lerp(start,end,u);
                    p+=(horse.right*(sign*.069f)-Vector3.up*.083f)*(4*u*(1-u));
                    strap.SetPosition(j,p);
                }
            }
            if (!bight) return;
            bight.enabled = rider.IsMounted && curl >= 0 && hands[0] && hands[1];
            if (!bight.enabled) return;
            // Continue through each fist, exiting beside the thumb. The free
            // leather falls back toward the saddle between the two hands.
            Vector3 left = reins[0].GetPosition(12);
            Vector3 right = reins[1].GetPosition(12);
            bight.SetPosition(0, left);
            bight.SetPosition(18, right);
            Vector3 a = left + hands[0].TransformVector(new Vector3(-4.4f,0,3.3f));
            Vector3 b = right + hands[1].TransformVector(new Vector3(4.4f,0,3.3f));
            float drop = Mathf.Sqrt(Mathf.Max(.0025f, .135f - (a-b).sqrMagnitude)) * .45f;
            for (int j=0; j<=16; j++)
            {
                float u = j / 16f;
                bight.SetPosition(j+1, Vector3.Lerp(a,b,u) -
                    (Vector3.up * drop + horse.forward * .069f) * (4*u*(1-u)));
            }
        }

        void OnDestroy()
        {
            if (rider) SetGrip(false);
            tack?.Dispose();
            if(coat) Destroy(coat);
            if(cornea) Destroy(cornea);
            if(iris) Destroy(iris);
            if(hair) Destroy(hair);
            if(dark) Destroy(dark);
            if(warm) Destroy(warm);
        }
    }
}
