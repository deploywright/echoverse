using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    // Generate in the explorer's bind space, retaining its skeleton, hands, boots and animation clips.
    // All additions live on the original renderer so first-person visibility still works.
    public sealed class ValleyTailor : MonoBehaviour
    {
        readonly List<Object> owned = new();
        readonly Dictionary<int,Mesh> cuts = new();
        Mesh source;
        Material skin, hide, brass, felt, linen;
        Texture2D weave;
        readonly List<FaceMotion> portraits = new();
        Texture2D iris;

        sealed class FaceMotion
        {
            readonly SkinnedMeshRenderer lead;
            readonly Material complexion, eyes;
            readonly System.Random gazeIntervals, blinkIntervals;
            Vector2 fixation, gazeOffset;
            float focusTime, blinkTimer;

            public FaceMotion(SkinnedMeshRenderer renderer, Material skin, Material gaze, int id)
            {
                lead=renderer;
                complexion=skin;
                eyes=gaze;
                gazeIntervals=new System.Random(1817+id*53);
                blinkIntervals=new System.Random(1821+id*97);
                blinkTimer=id==0?2.1f:.3f+(id*1.73f)%4.5f;
                focusTime=(id*.63f)%2;
            }

            public void Tick(float sun)
            {
                if(!lead || !lead.isVisible) return;
                complexion.SetColor("_EmissionColor",new Color(.082f,.039f,.02f)*sun);
                // Both eyes share a fixation. Short saccades alternate with a longer forward gaze.
                focusTime-=Time.deltaTime;
                if(focusTime<=0)
                {
                    bool forward=gazeIntervals.NextDouble()<.48;
                    focusTime=forward?1.6f: .45f+(float)gazeIntervals.NextDouble()*1.15f;
                    fixation=forward?Vector2.zero:new Vector2(
                        ((float)gazeIntervals.NextDouble()-.5f)*.187f,
                        ((float)gazeIntervals.NextDouble()-.5f)*.049f);
                }
                gazeOffset=Vector2.MoveTowards(gazeOffset,fixation,Time.deltaTime*1.45f);
                blinkTimer-=Time.deltaTime;
                if(blinkTimer<-.19f) blinkTimer=2.4f+(float)blinkIntervals.NextDouble()*3.1f;
                float blink=blinkTimer>=0?0:Mathf.Clamp01(Mathf.Min(-blinkTimer/.073f,(.19f+blinkTimer)/.117f));
                PoseLids(Mathf.SmoothStep(0,1,blink));
            }

            void PoseLids(float closure)
            {
                // Crop the iris at the closing margins instead of scaling the pupil
                // with the aperture. The lids meet below the centre of the eye.
                eyes.mainTextureScale=new Vector2(1,1-closure);
                eyes.mainTextureOffset=gazeOffset+Vector2.up*(.442f*closure);
                lead.SetBlendShapeWeight(0,100*closure);
            }
        }

        void LateUpdate()
        {
            var hub=WorldEngineHub.Instance;
            if(!hub || hub.Core==null || hub.Core.LegacyEngine.Clock.IsPaused) return;
            float sun=Mathf.Clamp01((hub.Core.TimeOfDayHours-6)*.5f)
                *Mathf.Clamp01((19-hub.Core.TimeOfDayHours)*.5f);
            foreach(var motion in portraits) motion.Tick(sun);
        }

        public void Fit(Transform actor, int style, Color colour)
        {
            var r = actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!r || !r.sharedMesh.isReadable) return;
            if (!source)
            {
                source = r.sharedMesh;
                skin = r.sharedMaterial;
                weave = new Texture2D(128,128,TextureFormat.RGBA32,true);
                owned.Add(weave);
                var rand = new System.Random(1805);
                for(int y=0;y<128;y++)
                    for(int x=0;x<128;x++)
                        weave.SetPixel(x,y,Color.white*(0.78f+(float)rand.NextDouble()*0.16f+((x+y)%4==0?0.06f:0)));
                weave.Apply(true,true);
                hide = Fabric(0x562F1B,0.39f);
                brass = Fabric(0xD6A354,0.62f);
                brass.SetFloat("_Metallic",0.7f);
                felt = Fabric(0x392C25,0.16f);
                linen = Fabric(0xE7D4AC,0.22f);
            }
            var assets=GetComponent<LivingValley>();
            bool portrait=assets && assets.portrait && assets.portrait.isReadable && assets.complexion && assets.pores;
            int cut = style;
            if (!cuts.TryGetValue(cut,out var mesh))
            {
                mesh = Tailor(source,r.bones,cut,portrait?assets.portrait:null);
                owned.Add(mesh);
                cuts[cut] = mesh;
            }
            var wool = Fabric(0xffffff,0.18f);
            wool.color = colour;
            r.sharedMesh = mesh;
            r.sharedMaterials = new[]{skin,wool,hide,brass,felt,linen,Fabric(TrouserHex(style),.12f),Fabric(HairHex(style),.13f)};
            if(portrait)
            {
                var face=Fabric(0xFFDEBA,.27f);
                face.mainTexture=assets.complexion;
                face.SetTexture("_BumpMap",assets.pores);
                face.SetFloat("_BumpScale",.57f);
                face.EnableKeyword("_NORMALMAP");
                face.SetTexture("_EmissionMap",assets.complexion);
                face.EnableKeyword("_EMISSION");
                var eyes=Fabric(0xFFFFFF,.68f);
                if(!iris){iris=ValleyPortrait.Iris();owned.Add(iris);}
                var map=iris;
                eyes.mainTexture=map;
                eyes.SetTexture("_EmissionMap",map);
                eyes.SetColor("_EmissionColor",new Color(.056f,.052f,.049f));
                eyes.EnableKeyword("_EMISSION");
                var materials=r.sharedMaterials;
                System.Array.Resize(ref materials,11);
                materials[10]=Fabric(0x65452F,.25f);
                materials[8]=face;materials[9]=eyes;
                r.sharedMaterials=materials;
                if(style>0)
                {
                    face.color=(style%6) switch
                    {
                        1 => new Color32(236,193,152,255),
                        2 => new Color32(252,223,198,255),
                        3 => new Color32(198,148,108,255),
                        4 => new Color32(244,204,172,255),
                        5 => new Color32(224,178,140,255),
                        _ => new Color32(248,212,182,255)
                    };
                    eyes.color=(style%4) switch
                    {
                        1 => new Color32(232,214,196,255),
                        2 => new Color32(244,209,173,255),
                        3 => new Color32(214,228,236,255),
                        _ => Color.white
                    };
                    materials[10].color=Color.Lerp(materials[7].color,Color.white,.14f);
                }
                portraits.Add(new FaceMotion(r,face,eyes,style));
            }
            var props = new MaterialPropertyBlock();
            props.SetColor("_ClothDye",colour);
            r.SetPropertyBlock(props,0);

        }

        static int HairHex(int style) => style switch
        {
            1 => 0x8A8782,  // Thomas (54) silver-grey
            2 => 0x8C6239,  // Jakob (22) warm chestnut
            3 => 0x9B968E,  // Martha (61) soft silver
            4 => 0x5E3A24,  // Clara (41) auburn walnut
            5 => 0x3D2E25,  // Martin (36) dark walnut
            6 => 0xB0894E,  // Lukas (29) sandy blond
            7 => 0x7A5438,  // Hannah (48) warm brown
            8 => 0x4A3424,  // Felix (25) espresso
            9 => 0x86796E,  // Greta (52) ash grey
            10 => 0x6E6C6A, // Heinrich (58) iron grey
            11 => 0x2F2926, // Otto (31) dark espresso
            12 => 0x78442C, // Elsa (39) copper auburn
            13 => 0x53402F, // Courier traveler
            14 => 0x6D5A47, // Herbalist traveler
            15 => 0x918272, // Merchant traveler
            16 => 0x262322, // Scout traveler
            _ => 0x352820,
        };

        static int TrouserHex(int style) => style == 0 ? 0x49423F : (style % 6) switch
        {
            1 => 0x695747,
            2 => 0x524E43,
            3 => 0x3E464D,
            4 => 0x5A493D,
            5 => 0x474942,
            _ => 0x49423F,
        };

        Material Fabric(int rgb,float gloss)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            owned.Add(m);
            m.color = new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            m.mainTexture = weave;
            m.SetFloat("_Smoothness",gloss);
            m.SetFloat("_Cull",0);
            return m;
        }

        static Mesh Tailor(Mesh original,Transform[] bones,int style,Mesh portrait)
        {
            int cut=style%5;
            int Bone(string name) => System.Array.FindIndex(bones,b=>b.name==name);
            int head=Bone("Head"), spine=Bone("Spine"), waist=Bone("Spine02");
            var points = new List<Vector3>(original.vertices);
            // Taper the change away from the collar and hat so both still fit.
            for(int i=0;!portrait && style>0 && i<points.Count;i++)
            {
                var p=points[i];
                if(p.y<1.51f || p.y>1.7f || Mathf.Abs(p.x)>.13f) continue;
                float jaw=Mathf.Clamp01(1-Mathf.Abs(p.y-1.57f)/.06f);
                float cheek=Mathf.Clamp01(1-Mathf.Abs(p.y-1.625f)/.065f);
                p.x*=1+jaw*(style%4-1.5f)*.065f+cheek*(style/4-1.5f)*.043f;
                p.z+=cheek*Mathf.InverseLerp(.14f,.2f,p.z)*(style%3-1)*.008f;
                points[i]=p;
            }
            var weights = new List<BoneWeight>(original.boneWeights);
            var uv = new List<Vector2>(original.uv);
            var faces = new List<int>[portrait?11:8];
            for(int i=0;i<faces.Length;i++) faces[i]=new List<int>();
            var tris = original.triangles;
            for(int i=0;i<tris.Length;i+=3)
            {
                Vector3 p = (points[tris[i]]+points[tris[i+1]]+points[tris[i+2]])/3;
                if(portrait && p.y>1.48f && Mathf.Abs(p.x)<.195f) continue;
                if(p.y>1 && p.y<1.59f && p.z < -0.07f && Mathf.Abs(p.x)<0.226f) continue;
                // Keep the hands outside the trouser pattern in the spread-arm bind pose.
                int slot=0;
                if(p.y<1.02f && Mathf.Abs(p.x)<.32f)
                    slot=p.y<.045f?4:p.y<.185f?0:6;
                if(p.y>.92f && p.y<1.46f && Mathf.Abs(p.x)<.166f) continue;
                if(p.y>1.04f && p.y<1.46f) slot=1;
                if(p.y>1.44f && p.y<1.63f && (p.z<.074f || Mathf.Abs(p.x)>.09f)) slot=4;
                if(p.y>1.57f && p.z<-.016f) continue;
                if(p.y>1.44f && p.y<1.585f && p.z<.005f && Mathf.Abs(p.x)<.162f) continue;
                for(int j=0;j<3;j++) faces[slot].Add(tris[i+j]);
            }
            // Tailored leather cuffs follow the wrist in bind space, with a turned linen edge.
            void Cuff(int hand,float side)
            {
                if(hand<0) return;
                Matrix4x4 frame=original.bindposes[hand].inverse;
                const int count=32;
                void Band(int slot,params Vector4[] rings)
                {
                    for(int j=0;j<rings.Length;j++)
                    {
                        var ring=rings[j];
                        for(int i=0;i<=count;i++)
                        {
                            float angle=i*(2*Mathf.PI/count);
                            float x=ring.y*Mathf.Cos(angle);
                            float z=ring.z*Mathf.Sin(angle);
                            int n=points.Count;
                            points.Add(frame.MultiplyPoint3x4(new Vector3(x+side*ring.w,ring.x,z+ring.w*.75f)));
                            weights.Add(new BoneWeight{boneIndex0=hand,weight0=1});
                            uv.Add(new Vector2(i*2f/count,ring.x*.09f));
                            if(i==0 || j==0) continue;
                            int k=n-count-1;
                            faces[slot].AddRange(new[]{k-1,k,n,n,n-1,k-1});
                        }
                    }
                }
                Band(2,new(-4,6.3f,5.9f,-2.6f),new(-3.6f,6.6f,6.1f,-2.5f),
                    new(1,5.45f,5,-1.15f),new(3.5f,5.25f,4.8f,-.55f),new(3.8f,5,4.6f,-.52f));
                Band(5,new(3.6f,5,4.6f,-.52f),new(4.6f,4.95f,4.5f,-.45f),new(4.8f,3.5f,3.2f,-.45f));
            }
            Cuff(Bone("LeftHand"),1);
            Cuff(Bone("RightHand"),-1);

            // Profile samples are (height, half width, half depth, sagittal offset).
            bool drape=false, millinery=false, coat=true;
            void Turn(int slot,int bone,float dx,params Vector4[] profile)
            {
                int steps=drape||coat?112:48;
                for(int j=0;j<profile.Length;j++)
                {
                    var p=profile[j];
                    for(int i=0;i<=steps;i++)
                    {
                        float a=i*Mathf.PI*2/steps;
                        float fold=slot==1 ? 1+0.017f*Mathf.Sin(11*a+p.x*5) : 1;
                        int n=points.Count;
                        float height=p.x;
                        float s=Mathf.Sin(a), c=Mathf.Cos(a);
                        if(coat)
                        {
                            float flare=Mathf.InverseLerp(1.04f,.78f,height);
                            float tension=Mathf.Exp(-Mathf.Pow((height-1.13f)*16,2));
                            float phase=9*a+1.8f*Mathf.Sin(2*a)+cut+height*3;
                            fold+=flare*(.046f*Mathf.Sin(phase)+.017f*Mathf.Cos(phase*2))
                                +tension*.023f*Mathf.Sin(52*height+4*s);
                            height+=flare*(.011f*Mathf.Sin(phase)-.045f*Mathf.Max(0,-c));
                        }
                        if(drape)
                        {
                            // Folds deepen towards the free hem. The back hangs lower than the shoulders.
                            float drop=Mathf.InverseLerp(1.53f,1.35f,p.x);
                            float phase=12*a+1.35f*Mathf.Sin(3*a)+.36f*drop+cut;
                            fold+=drop*(.052f*Mathf.Sin(phase)+.019f*Mathf.Cos(2*phase)
                                +.026f*Mathf.Sin(7*a-.5f*drop));
                            height+=drop*(.025f*s*s-.053f*Mathf.Max(0,-c)+.007f*Mathf.Sin(phase));
                        }
                        if(millinery)
                        {
                            float edge=Mathf.InverseLerp(.105f,.161f,p.y);
                            height+=edge*(.018f*s*s-.009f*c+.004f*s)-.009f;
                        }
                        if(portrait && style>0 && bone==head && p.x>1.69f)
                        {
                            // Fit the felt to the scanned forehead and curl the unsupported edge.
                            float edge=Mathf.InverseLerp(.11f,.16f,p.y);
                            height-=.018f+.004f*c;
                            height+=edge*(.017f*s*s+.005f*s);
                            fold*=.89f;
                        }
                        points.Add(new Vector3(dx+s*p.y*fold,height,p.w+c*p.z*fold));
                        uv.Add(new Vector2(i*3f/steps,p.x*3));
                        float blend=bone==waist?Mathf.InverseLerp(1.09f,1.39f,p.x):0;
                        weights.Add(new BoneWeight{boneIndex0=bone,boneIndex1=spine,weight0=1-blend,weight1=blend});
                        if(i==0||j==0) continue;
                        int k=n-steps-1;
                        faces[slot].AddRange(new[]{k-1,k,n,n,n-1,k-1});
                    }
                }
            }
            float hem=cut==0?0.82f:cut==2?0.74f:0.9f;
            Turn(1,waist,0,new(hem,.246f,.198f,.079f),new(hem+.009f,.247f,.199f,.079f),
                new((hem+.97f)*.5f,.224f,.183f,.082f),new(.97f,.206f,.172f,.084f),
                new(1.025f,.199f,.176f,.084f),new(1.09f,.19f,.17f,.084f),
                new(1.11f,.2f,.175f,.082f),new(1.14f,.198f,.17f,.079f),new(1.18f,.206f,.174f,.076f),new(1.26f,.213f,.163f,.068f),
                new(1.39f,.235f,.166f,.052f),new(1.46f,.203f,.142f,.038f),new(1.5f,.077f,.083f,.056f));
            coat=false;
            Turn(2,waist,0,new(1.027f,.205f,.18f,.084f),new(1.092f,.2f,.179f,.084f));
            drape=true;
            Turn(cut%2==0?4:5,spine,0,new(1.36f,.307f,.201f,.048f),new(1.397f,.291f,.194f,.047f),
                new(1.438f,.272f,.187f,.044f),new(1.47f,.243f,.174f,.041f),
                new(1.51f,.144f,.143f,.046f),new(1.55f,.12f,.12f,.055f),new(1.56f,.09f,.082f,.061f));
            Turn(2,spine,0,new(1.356f,.308f,.202f,.048f),new(1.36f,.31f,.204f,.048f),
                new(1.371f,.305f,.202f,.048f));
            Turn(5,spine,0,new(1.372f,.304f,.201f,.048f),new(1.374f,.303f,.2f,.048f));
            drape=false;
            // A folded neckcloth and a clasp fixed to the chest, clear of the rotating jaw.
            Turn(4,spine,0,new(1.481f,.135f,.156f,.04f),new(1.517f,.145f,.16f,.04f),
                new(1.528f,.127f,.141f,.04f),new(1.542f,.132f,.145f,.04f),
                new(1.553f,.115f,.124f,.04f),new(1.554f,.084f,.102f,.04f));
            Turn(2,spine,0,new(1.412f,.017f,.009f,.242f),new(1.457f,.024f,.012f,.225f),
                new(1.49f,.014f,.009f,.207f));
            Turn(3,spine,0,new(1.427f,0,0,.242f),new(1.43f,.012f,.006f,.242f),
                new(1.441f,.015f,.008f,.239f),new(1.453f,.011f,.006f,.235f),new(1.456f,0,0,.234f));
            for(int i=0;i<6;i++)
            {
                float y=1.06f+i*.064f,z=i==0?.267f:.26f-i*.009f;
                float radius=i==0?.027f:.010f;
                Turn(3,waist,0,new(y-radius,0,0,z),new(y,radius,.01f,z),new(y+radius,0,0,z));
            }
            if(!portrait && (cut==2 || cut==4))
                Turn(7,head,0,new(1.465f+.014f*(style%3),.024f,.021f,.157f),new(1.505f,.063f,.051f,.143f),
                    new(1.55f,.084f,.073f,.129f),new(1.58f,.079f,.058f,.127f));
            if(portrait && style==0)
            {
                millinery=true;
                Turn(4,head,0,new(1.702f,.072f,.091f,.071f),new(1.7f,.125f,.143f,.071f),
                    new(1.701f,.158f,.172f,.071f),new(1.706f,.158f,.172f,.071f),
                    new(1.707f,.122f,.141f,.071f),new(1.71f,.104f,.121f,.071f),
                    new(1.773f,.096f,.111f,.069f),new(1.792f,.089f,.104f,.068f),
                    new(1.798f,.077f,.095f,.068f),new(1.791f,.063f,.082f,.068f),
                    new(1.78f,0,0,.068f));
                Turn(2,head,0,new(1.711f,.106f,.124f,.071f),new(1.735f,.103f,.12f,.071f));
                Turn(2,head,0,new(1.7f,.159f,.173f,.071f),new(1.707f,.159f,.173f,.071f));
            }
            else
            {
            if (ValleyPortrait.UsesCoif(style))
            {
                // Gathered linen cap, turned hem and nape roll.
                int cloth = style == 7 || style == 4 ? 5 : 1;
                Turn(cloth,head,0,new(1.665f,.094f,.105f,.050f),
                    new(1.703f,.116f,.132f,.043f),new(1.753f,.106f,.118f,.04f),
                    new(1.786f,.069f,.075f,.038f),new(1.796f,.001f,.001f,.035f));
                Turn(5,head,0,new(1.668f,.098f,.11f,.051f),new(1.685f,.11f,.122f,.051f));
                Turn(7,head,0,new(1.548f,.022f,.022f,-.038f),new(1.587f,.061f,.052f,-.05f),
                    new(1.641f,.074f,.065f,-.038f),new(1.684f,.065f,.049f,-.025f));
            }
            else
            {
            float brim=style==16?.195f:style==13?.118f:(style>6 && cut%2==0?.138f:cut==1?.132f:cut==3?.16f:.185f);
            float crown=style==15?.145f:style==13?.082f:(cut==0?.119f:cut==3?.136f:.095f);
            Turn(cut==1?1:4,head,0,new(1.701f,.084f,.095f,.077f),new(1.702f,brim,brim*1.1f,.077f),
                new(1.712f,brim,brim*1.1f,.077f),new(1.719f,.128f,.145f,.077f),
                new(1.7f+crown,.107f,.117f,.077f),new(1.716f+crown,.086f,.094f,.077f),
                new(1.712f+crown,0,0,.077f));
            Turn(2,head,0,new(1.72f,.13f,.148f,.077f),new(1.748f,.126f,.142f,.077f));
            }
            }
            int portraitStart=points.Count;
            var blink=portrait?ValleyPortrait.Append(portrait,style,head,points,weights,uv,faces):null;
            Vector3[] speech = null;
            if (portrait && style > 0)
            {
                speech = new Vector3[points.Count];
                for (int i = portraitStart; i < points.Count; i++)
                {
                    var p = points[i];
                    float jaw = Mathf.InverseLerp(1.621f,1.544f,p.y);
                    if (ValleyPortrait.UsesCoif(style))
                    {
                        p.x *= 1 - jaw * (.12f + .012f * (style % 4));
                        p.z -= .005f * Mathf.InverseLerp(.168f,.205f,p.z);
                        points[i] = p;
                    }
                    float chin = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.584f,1.563f,p.y));
                    float front = Mathf.InverseLerp(.084f,.16f,p.z);
                    float lip = Mathf.InverseLerp(.041f,.016f,Mathf.Abs(p.x));
                    speech[i] = new Vector3(0,-.011f,-.003f) * (chin * front * (.55f + .45f * lip));
                }
            }
            var mesh=new Mesh{name="Valley coat "+cut};
            if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.bindposes=original.bindposes;
            mesh.boneWeights=weights.ToArray();
            mesh.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();
            // Preserve imported shading across the split UV islands of the original clothing.
            var generated=mesh.normals;
            var imported=original.normals;
            if(imported.Length==original.vertexCount)
            {
                System.Array.Copy(imported,generated,imported.Length);
                mesh.normals=generated;
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if(blink!=null) mesh.AddBlendShapeFrame("Blink",100,blink,null,null);
            if(speech!=null) mesh.AddBlendShapeFrame("SpeechJaw",100,speech,null,null);
            if(style==0 && Bone("LeftHand")>=0 && Bone("RightHand")>=0)
                AddOarGrip(mesh,original,Bone("LeftHand"),Bone("RightHand"));
            return mesh;
        }

        // The explorer rig ends at each wrist. Work in hand-local centimetres
        // to close the existing finger geometry without changing skeleton paths.
        static void AddOarGrip(Mesh mesh,Mesh source,int left,int right)
        {
            var weights=source.boneWeights;
            var bind=source.bindposes;
            var fromLeft=bind[left].inverse;
            var fromRight=bind[right].inverse;
            var open=mesh.vertices;
            var closed=mesh.vertices;
            var delta=new Vector3[open.Length];
            for(int i=0;i<weights.Length;i++)
            {
                int joint=weights[i].boneIndex0;
                if(joint!=left && joint!=right) continue;
                var p=bind[joint].MultiplyPoint3x4(open[i]);
                if(p.y<5 || p.y>26) continue;
                float mirror=joint==left?1:-1;
                float lateral=.8f*mirror*p.x-.6f*p.z;
                float back=.6f*mirror*p.x+.8f*p.z;
                float thumb=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-3.2f,-5.1f,lateral));
                float length=Mathf.Max(0,p.y-10);
                float angle=length*.274f;
                float radius=Mathf.Clamp(3.05f+(back+1.15f)*.68f,2.24f,4.4f);
                // Preserve palm length behind the knuckles instead of bunching vertices at the grip.
                float y=Mathf.Min(10,p.y)+Mathf.Sin(angle)*radius;
                float z=-4+Mathf.Cos(angle)*radius;
                float span=lateral*.76f;
                // The opposing thumb folds underneath from the wrist side.
                float arc=Mathf.InverseLerp(8,19,p.y)*2.15f;
                y=Mathf.Lerp(y,10-Mathf.Cos(arc)*3.25f,thumb);
                z=Mathf.Lerp(z,-4-Mathf.Sin(arc)*3f,thumb);
                span=Mathf.Lerp(span,-4.1f+arc*.52f,thumb);
                var bent=new Vector3(mirror*(.8f*span+.6f*z),y,-.6f*span+.8f*z);
                float mix=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,11,p.y));
                delta[i]=(joint==left?fromLeft:fromRight).MultiplyVector(bent-p)*mix;
                closed[i]+=delta[i];
            }
            var normals=mesh.normals;
            mesh.vertices=closed;
            mesh.RecalculateNormals();
            var normalDelta=mesh.normals;
            for(int i=0;i<normals.Length;i++) normalDelta[i]=delta[i].sqrMagnitude>0 ? normalDelta[i]-normals[i] : Vector3.zero;
            mesh.vertices=open;
            mesh.normals=normals;
            mesh.AddBlendShapeFrame("OarGrip",100,delta,normalDelta,null);
        }

        void OnDestroy() { foreach(var item in owned) if(item) Destroy(item); }
    }
}
