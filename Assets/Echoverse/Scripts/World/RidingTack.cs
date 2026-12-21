using UnityEngine;
using Echoverse.Exploration;

namespace Echoverse.World
{
    // All anchor offsets are metres in the horse frame. Do not parent to the
    // imported saddle or foot transforms, which have different unit scales.
    internal sealed class RidingTack
    {
        readonly Transform horse,head,muzzle;
        readonly float[] noseFit=new float[32], browFit=new float[17];
        SkinnedMeshRenderer model;
        readonly PlayerCharacterController rider;
        readonly Transform[] toes=new Transform[2], ankles=new Transform[2];
        readonly LineRenderer[] irons=new LineRenderer[2], leathers=new LineRenderer[2],
            cheeks=new LineRenderer[2], bits=new LineRenderer[2];
        readonly LineRenderer brow, band;
        readonly Material leather,bronze,wool,braid;
        readonly Mesh saddleCloth;
        readonly GameObject saddleLining;
        readonly Vector3[] attachments=new Vector3[2];
        public Vector3 Bit(int side)=>attachments[side];

        public RidingTack(Transform horse,Transform head,Transform muzzle,PlayerCharacterController player,SkinnedMeshRenderer body)
        {
            model=body;
            this.horse=horse;
            this.head=head;
            this.muzzle=muzzle;
            rider=player;
            leather=Finish(0x562E1C,.36f,.03f);
            bronze=Finish(0xD1A364,.58f,.69f);
            wool=Finish(0x722E25,.14f,0);
            braid=Finish(0xC89B5E,.23f,0);
            saddleCloth=CutBlanket();
            saddleLining=new GameObject("Quilted saddlecloth and girth");
            saddleLining.transform.SetParent(horse,false);
            saddleLining.AddComponent<MeshFilter>().sharedMesh=saddleCloth;
            saddleLining.AddComponent<MeshRenderer>().sharedMaterials=new[]{wool,braid,leather};
            var bones=rider.visualRoot.GetComponentsInChildren<Transform>(true);
            for(int i=0;i<2;i++)
            {
                string side=i==0?"Left":"Right";
                toes[i]=System.Array.Find(bones,b=>b.name==side+"ToeBase");
                ankles[i]=System.Array.Find(bones,b=>b.name==side+"Foot");
                irons[i]=Strap(side+" stirrup iron",bronze,9,.012f,true);
                leathers[i]=Strap(side+" stirrup leather",leather,4,.031f);
                cheeks[i]=Strap(side+" cheekpiece",leather,Stations+3,.019f);
                buckles[i]=Strap(side+" bridle buckle",bronze,4,.004f,true);
                tongues[i]=Strap(side+" buckle tongue",bronze,2,.003f);
                bits[i]=Strap(side+" snaffle ring",bronze,20,.009f,true);
            }
            brow=Strap("Browband",leather,17,.023f);
            band=Strap("Cavesson",leather,32,.022f,true);
            foreach(var r in horse.GetComponentsInChildren<MeshRenderer>(true))
                if(r.name=="HorseBridle" || r.name=="Stirrup") r.enabled=false;
        }

        // Cross sections measured on the standing bay, in the same frame as the irons.
        static Mesh CutBlanket()
        {
            var vertices=new System.Collections.Generic.List<Vector3>();
            var parts=new[]{new System.Collections.Generic.List<int>(),new System.Collections.Generic.List<int>(),new System.Collections.Generic.List<int>()};
            void Grid(int cols,int rows,System.Func<int,int,Vector3> point,System.Func<int,int,int> fabric,bool flip)
            {
                for(int j=0;j<=rows;j++)
                for(int i=0;i<=cols;i++)
                {
                    int n=vertices.Count;
                    vertices.Add(point(i,j));
                    if(i==0||j==0) continue;
                    int k=n-cols-1;
                    var f=parts[fabric(i,j)];
                    int a=flip?k:n-1,b=flip?n-1:k;
                    f.Add(k-1);f.Add(a);f.Add(n);f.Add(n);f.Add(b);f.Add(k-1);
                }
            }
            foreach(int side in new[]{-1,1})
            {
                Grid(80,40,(i,j)=>{
                    float u=i/80f,v=j/40f;
                    float end=Mathf.Abs(2*u-1);
                    float z=Mathf.Lerp(-.48f,.39f,u);
                    float y=1.49f-v*.425f+.062f*Mathf.Pow(end,14)*v*v-.017f*Mathf.Sin(u*3)*v;
                    float dart=Mathf.Cos(31.416f*u)*Mathf.Cos(15.708f*v);
                    float x=.298f-.131f*Mathf.Pow(1-v,3)+.008f*end+.004f*dart;
                    // Recess the fabric beneath the leather flaps, leaving the binding proud.
                    float inset=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.91f,.65f,end));
                    x-=.046f*inset*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.085f,1.16f,y));
                    return new Vector3(side*x,y,z);
                },(i,j)=>{
                    int edge=Mathf.Min(Mathf.Min(i-1,80-i),40-j);
                    return edge==0?2:edge==1||edge==4?1:0;
                },side<0);
            }
            Grid(10,64,(i,j)=>{
                float t=Mathf.PI*(j/64f-.5f);
                float x=.285f*Mathf.Sin(t)*(1+.19f*Mathf.Pow(Mathf.Cos(t),2));
                float y=1.19f-.385f*Mathf.Cos(t);
                return new Vector3(x,y,.124f+.009f*i);
            },(i,j)=>i==2||i==9?1:2,true);
            var mesh=new Mesh{name="Bound saddle wool and belly strap"};
            mesh.SetVertices(vertices);
            mesh.subMeshCount=parts.Length;
            for(int i=0;i<parts.Length;i++) mesh.SetTriangles(parts[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Finish(int rgb,float gloss,float metal)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            m.SetFloat("_Smoothness",gloss);
            m.SetFloat("_Metallic",metal);
            m.SetFloat("_Cull",0);
            return m;
        }

        LineRenderer Strap(string name,Material mat,int count,float width,bool loop=false)
        {
            var line=new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(horse,false);
            line.positionCount=count;
            line.loop=loop;
            line.widthMultiplier=width;
            line.useWorldSpace=true;
            line.numCornerVertices=3;
            line.generateLightingData=true;
            line.sharedMaterial=mat;
            return line;
        }

        // Intersect each strap plane with the posed horse once. Store the
        // radial distance to the first crossing, not a camera-dependent outline.
        static void Section(Vector3[] vertices,int[] triangles,Vector3 origin,Vector3 axis,
            Vector3 side,Vector3 up,float[] radii,float fallback)
        {
            for(int i=0;i<radii.Length;i++) radii[i]=float.PositiveInfinity;
            for(int k=0;k<triangles.Length;k+=3)
            {
                var a=vertices[triangles[k]]-origin;
                var b=vertices[triangles[k+1]]-origin;
                var c=vertices[triangles[k+2]]-origin;
                float da=Vector3.Dot(a,axis),db=Vector3.Dot(b,axis),dc=Vector3.Dot(c,axis);
                if((da<0)==(db<0) && (db<0)==(dc<0)) continue;
                if((da<0)==(db<0)){(a,c)=(c,a);(da,dc)=(dc,da);}
                else if((da<0)==(dc<0)){(a,b)=(b,a);(da,db)=(db,da);}
                var start=Vector3.Lerp(a,b,da/(da-db));
                var step=Vector3.Lerp(a,c,da/(da-dc))-start;
                if(start.sqrMagnitude>.13f) continue;
                for(int i=0;i<radii.Length;i++)
                {
                    float angle=radii.Length==2 ? i*Mathf.PI : i*Mathf.PI/16;
                    var ray=side*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    var across=Vector3.Cross(axis,ray);
                    float denom=Vector3.Dot(step,across);
                    if(Mathf.Abs(denom)<1e-7f) continue;
                    float t=-Vector3.Dot(start,across)/denom;
                    if(t<0 || t>1) continue;
                    float distance=Vector3.Dot(start+t*step,ray);
                    if(distance>.042f && distance<.235f) radii[i]=Mathf.Min(radii[i],distance);
                }
            }
            for(int i=0;i<radii.Length;i++)
                radii[i]=float.IsInfinity(radii[i])?fallback:radii[i]+.005f;
        }

        const int Stations = 14;
        readonly float[,] cheekFit = new float[2, Stations + 1];
        readonly LineRenderer[] buckles = new LineRenderer[2], tongues = new LineRenderer[2];

        // A cheekpiece runs behind the eye. Measure its surface along the
        // head-to-muzzle axis, independently for each side of the skull.
        static Vector3 Centre(int k, Vector3 head, Vector3 muzzle, Vector3 axis, Vector3 crest)
        {
            float u = k / (float)Stations;
            float height = Mathf.Lerp(.075f, -.026f, u) - .042f * Mathf.Sin(u * Mathf.PI);
            return Vector3.Lerp(head - axis * .054f, muzzle - axis * .025f, u) + crest * height;
        }

        void FitCheeks(Vector3[] v, int[] triangles, Vector3 axis, Vector3 side, Vector3 crest)
        {
            var pair = new float[2];
            for (int k = 0; k <= Stations; k++)
            {
                var origin = Centre(k, head.position, muzzle.position, axis, crest);
                Section(v, triangles, origin, axis, -side, crest, pair, Mathf.Lerp(.13f,.086f,k/(float)Stations));
                for (int i = 0; i < 2; i++) cheekFit[i,k] = pair[i] + .005f;
            }
        }

        void FitBuckle(int i, Vector3 outward)
        {
            var line = cheeks[i];
            var along = (line.GetPosition(7) - line.GetPosition(5)).normalized;
            var across = Vector3.Cross(along, outward).normalized;
            var p = line.GetPosition(6) + outward * .004f;
            var a = along * .018f;
            var b = across * .014f;
            var rim = buckles[i];
            rim.SetPosition(0, p-a-b);
            rim.SetPosition(1, p-a+b);
            rim.SetPosition(2, p+a+b);
            rim.SetPosition(3, p+a-b);
            tongues[i].SetPosition(0, p-a);
            tongues[i].SetPosition(1, p+a+outward*.002f);
        }

        public void Pose()
        {
            Vector3 axis=(muzzle.position-head.position).normalized;
            Vector3 crest=Vector3.Cross(axis,horse.right).normalized;
            Vector3 side=Vector3.Cross(crest,axis).normalized;
            Vector3 snout=muzzle.position-axis*.065f+crest*.017f;
            Vector3 poll=head.position+axis*.085f+crest*.052f;
            if(model)
            {
                var mesh=new Mesh();
                model.BakeMesh(mesh);
                var vertices=mesh.vertices;
                var triangles=mesh.triangles;
                for(int j=0;j<vertices.Length;j++) vertices[j]=model.transform.TransformPoint(vertices[j]);
                Section(vertices,triangles,snout,axis,side,crest,noseFit,.087f);
                Section(vertices,triangles,poll,axis,side,crest,browFit,.143f);
                FitCheeks(vertices,triangles,axis,side,crest);
                Object.Destroy(mesh);
                model=null;
            }
            for(int i=0;i<32;i++)
            {
                float a=i*Mathf.PI/16;
                var direction=side*Mathf.Cos(a)+crest*Mathf.Sin(a);
                band.SetPosition(i,snout+direction*noseFit[i]);
                if(i<=16)
                    brow.SetPosition(i,poll+direction*browFit[i]);
            }
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                var outwards=side*sign;
                var bit=muzzle.position+outwards*Mathf.Max(.092f,cheekFit[i,Stations])-crest*.035f;
                attachments[i]=bit-axis*.034f;
                for(int k=0;k<20;k++)
                {
                    float a=k*Mathf.PI/10;
                    bits[i].SetPosition(k,bit+.034f*(axis*Mathf.Cos(a)+crest*Mathf.Sin(a)));
                }
                var cheek=cheeks[i];
                cheek.SetPosition(0,head.position-axis*.105f+outwards*.09f+crest*.103f);
                for(int k=0;k<=Stations;k++)
                    cheek.SetPosition(k+1,Centre(k,head.position,muzzle.position,axis,crest)+outwards*cheekFit[i,k]);
                cheek.SetPosition(Stations+2,bit-axis*.023f+crest*.025f);
                // Join the browband to the same cheek anchor on both sides.
                brow.SetPosition(i==0 ? 16 : 0, cheek.GetPosition(5));
                FitBuckle(i,outwards);
                PlaceIron(i,sign);
            }
        }

        void PlaceIron(int index,float sign)
        {
            var side=horse.right*sign;
            var up=horse.up;
            var front=horse.forward;
            Vector3 seat=horse.position+side*.26f+up*1.51f+front*.055f;
            Vector3 basePoint=horse.position+side*.351f+up*.98f+front*.055f;
            var toe=toes[index];
            var ankle=ankles[index];
            if(rider.IsMounted && toe && ankle)
            {
                basePoint=Vector3.Lerp(ankle.position,toe.position,.83f)-up*.051f;
                var forward=Vector3.ProjectOnPlane(toe.position-ankle.position,up).normalized;
                side=Vector3.Cross(up,forward)*sign;
            }
            var iron=irons[index];
            iron.SetPosition(0,basePoint-side*.076f);
            iron.SetPosition(1,basePoint+side*.076f);
            for(int j=0;j<=6;j++)
            {
                float angle=j*Mathf.PI/6;
                iron.SetPosition(j+2,basePoint+side*(Mathf.Cos(angle)*.078f)+up*(.064f+.094f*Mathf.Sin(angle)));
            }
            var strap=leathers[index];
            strap.SetPosition(0,seat);
            strap.SetPosition(1,Vector3.Lerp(seat,basePoint,.24f)+horse.right*(sign*.06f));
            strap.SetPosition(2,Vector3.Lerp(seat,basePoint,.48f)+horse.right*(sign*.044f));
            strap.SetPosition(3,basePoint+up*.158f);
        }

        public void Dispose()
        {
            Object.Destroy(saddleLining);Object.Destroy(saddleCloth);
            Object.Destroy(wool);Object.Destroy(braid);
            Object.Destroy(leather);Object.Destroy(bronze);
            foreach(var line in irons) if(line) Object.Destroy(line.gameObject);
            foreach(var line in leathers) if(line) Object.Destroy(line.gameObject);
            foreach(var line in buckles) if(line) Object.Destroy(line.gameObject);
            foreach(var line in tongues) if(line) Object.Destroy(line.gameObject);
            foreach(var line in cheeks) if(line) Object.Destroy(line.gameObject);
            foreach(var line in bits) if(line) Object.Destroy(line.gameObject);
            if(brow) Object.Destroy(brow.gameObject);
            if(band) Object.Destroy(band.gameObject);
        }
    }
}
