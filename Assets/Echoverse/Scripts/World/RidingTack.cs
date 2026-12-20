using UnityEngine;
using Echoverse.Exploration;

namespace Echoverse.World
{
    // All anchor offsets are metres in the horse frame. Do not parent to the
    // imported saddle or foot transforms, which have different unit scales.
    internal sealed class RidingTack
    {
        readonly Transform horse,head,muzzle;
        readonly PlayerCharacterController rider;
        readonly Transform[] toes=new Transform[2], ankles=new Transform[2];
        readonly LineRenderer[] irons=new LineRenderer[2], leathers=new LineRenderer[2],
            cheeks=new LineRenderer[2], bits=new LineRenderer[2];
        readonly LineRenderer brow, band;
        readonly Material leather,bronze;
        readonly Vector3[] attachments=new Vector3[2];
        public Vector3 Bit(int side)=>attachments[side];

        public RidingTack(Transform horse,Transform head,Transform muzzle,PlayerCharacterController player)
        {
            this.horse=horse;
            this.head=head;
            this.muzzle=muzzle;
            rider=player;
            leather=Finish(0x562E1C,.36f,.03f);
            bronze=Finish(0xD1A364,.58f,.69f);
            var bones=rider.visualRoot.GetComponentsInChildren<Transform>(true);
            for(int i=0;i<2;i++)
            {
                string side=i==0?"Left":"Right";
                toes[i]=System.Array.Find(bones,b=>b.name==side+"ToeBase");
                ankles[i]=System.Array.Find(bones,b=>b.name==side+"Foot");
                irons[i]=Strap(side+" stirrup iron",bronze,9,.014f,true);
                leathers[i]=Strap(side+" stirrup leather",leather,4,.044f);
                cheeks[i]=Strap(side+" cheekpiece",leather,6,.028f);
                bits[i]=Strap(side+" snaffle ring",bronze,20,.009f,true);
            }
            brow=Strap("Browband",leather,17,.033f);
            band=Strap("Cavesson",leather,32,.029f,true);
            foreach(var r in horse.GetComponentsInChildren<MeshRenderer>(true))
                if(r.name=="HorseBridle" || r.name=="Stirrup") r.enabled=false;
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

        public void Pose()
        {
            Vector3 axis=(muzzle.position-head.position).normalized;
            Vector3 crest=Vector3.Cross(axis,horse.right).normalized;
            Vector3 side=Vector3.Cross(crest,axis).normalized;
            Vector3 snout=muzzle.position-axis*.065f;
            Vector3 poll=head.position+axis*.085f;
            for(int i=0;i<32;i++)
            {
                float a=i*Mathf.PI/16;
                var p=snout+side*(.111f*Mathf.Cos(a))+crest*(.021f+.139f*Mathf.Sin(a));
                band.SetPosition(i,p);
                if(i<=16)
                    brow.SetPosition(i,poll+side*(.151f*Mathf.Cos(a))+crest*(.052f+.176f*Mathf.Sin(a)));
            }
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                var outwards=side*sign;
                var bit=muzzle.position+outwards*.108f-crest*.035f;
                attachments[i]=bit-axis*.028f;
                for(int k=0;k<20;k++)
                {
                    float a=k*Mathf.PI/10;
                    bits[i].SetPosition(k,bit+.034f*(axis*Mathf.Cos(a)+crest*Mathf.Sin(a)));
                }
                var cheek=cheeks[i];
                cheek.SetPosition(0,bit);
                cheek.SetPosition(1,snout+outwards*.112f+crest*.017f);
                cheek.SetPosition(2,head.position+axis*.21f+outwards*.143f);
                cheek.SetPosition(3,poll+outwards*.151f+crest*.052f);
                cheek.SetPosition(4,head.position+outwards*.136f+crest*.063f);
                cheek.SetPosition(5,head.position-axis*.105f+outwards*.09f+crest*.103f);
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
            Object.Destroy(leather);Object.Destroy(bronze);
            foreach(var line in irons) if(line) Object.Destroy(line.gameObject);
            foreach(var line in leathers) if(line) Object.Destroy(line.gameObject);
            foreach(var line in cheeks) if(line) Object.Destroy(line.gameObject);
            foreach(var line in bits) if(line) Object.Destroy(line.gameObject);
            if(brow) Object.Destroy(brow.gameObject);
            if(band) Object.Destroy(band.gameObject);
        }
    }
}
