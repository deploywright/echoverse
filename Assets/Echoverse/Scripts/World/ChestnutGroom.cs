using System.Collections.Generic;
using UnityEngine;
using Echoverse.Exploration;

namespace Echoverse.World
{
    // Tapered, double sided locks following the same bind poses as the chestnut.
    public sealed class ChestnutGroom : MonoBehaviour
    {
        Mesh hair;
        PlayerCharacterController rider;
        Transform nose, horse;
        readonly Transform[] hands=new Transform[2];
        readonly LineRenderer[] reins=new LineRenderer[2];
        Material dark, warm;
        RidingTack tack;

        void Start()
        {
            var horse=FindFirstObjectByType<HorseController>();
            if (!horse) return;
            var body=horse.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!body || !body.sharedMesh.isReadable) return;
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
            for(int lockId=0;lockId<660;lockId++)
            {
                bool mane=lockId<360;
                float d=R(0,1), z=.36f+d*.67f;
                float side=random.NextDouble()<.76?1:-1;
                float len=R(.15f,.34f), radius=R(.043f,.084f), angle=R(0,6.28f);
                float thickness=R(.003f,.013f);
                float reach=R(.84f,1.07f);
                var triangles=faces[random.Next(5)==0?1:0];
                for(int j=0;j<=8;j++)
                {
                    float t=j/8f;
                    Vector3 p,axis;
                    BoneWeight bw;
                    if(mane)
                    {
                        float root=1.50f+.53f*d-.087f*d*d;
                        p=new Vector3(side*(.128f*Mathf.Sin(t*2.16f)+.012f*d),
                            root+.081f*Mathf.Sin(t*3.9f)-len*t*t,z-t*.105f);
                        axis=Vector3.forward;
                        bw=Weights(neck,d*3.54f+.22f);
                    }
                    else
                    {
                        float u=t*reach;
                        float span=radius*(.58f+.8f*Mathf.Sin(t*2.66f));
                        p=new Vector3(span*Mathf.Cos(angle+t*.52f),1.38f+span*Mathf.Sin(angle+t*.52f),-.72f-u);
                        axis=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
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
            }
        }

        void LateUpdate()
        {
            if(!rider||!nose||!horse) return;
            tack?.Pose();
            for(int i=0;i<2;i++)
            {
                if(!hands[i]||!reins[i]) continue;
                var strap=reins[i];
                strap.enabled=rider.IsMounted;
                if(!strap.enabled) continue;
                float sign=i==0?-1:1;
                Vector3 start=tack!=null?tack.Bit(i):nose.position+horse.right*(sign*.098f);
                Vector3 end=hands[i].position+horse.forward*.062f;
                for(int j=0;j<strap.positionCount;j++)
                {
                    float u=j/12f;
                    var p=Vector3.Lerp(start,end,u);
                    p+=(horse.right*(sign*.135f)-Vector3.up*.105f)*(4*u*(1-u));
                    strap.SetPosition(j,p);
                }
            }
        }

        void OnDestroy()
        {
            tack?.Dispose();
            if(hair) Destroy(hair);
            if(dark) Destroy(dark);
            if(warm) Destroy(warm);
        }
    }
}
