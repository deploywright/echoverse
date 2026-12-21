using UnityEngine;
using Newtonsoft.Json.Linq;

namespace Echoverse.World
{
    // A camera-facing woodland listener, built at runtime without colliders.
    public sealed class LittleListener : MonoBehaviour
    {
        ValleyAI link;
        Transform root, eyes, left, right, tail;
        Material fur, ink, cream, glow;
        float pulse, energy;
        string heard;
        int applied;
        public Vector3 WorldAnchor { get; private set; }
        Material Coat(Color tint)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color=tint;
            m.SetFloat("_Smoothness",.24f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",tint*.2f);
            return m;
        }
        Transform Shape(Transform parent,string label,Material m,Vector3 pos,Vector3 size,float tilt=0)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            part.name=label;
            var collider=part.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            var r=part.GetComponent<Renderer>();
            r.sharedMaterial=m;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var t=part.transform;
            t.SetParent(parent,false);
            t.localPosition=pos;
            t.localScale=size;
            t.localRotation=Quaternion.Euler(0,0,tilt);
            return t;
        }
        void Start()
        {
            link=GetComponent<ValleyAI>();
            link.OnSound+=Respond;
            root=new GameObject("Echo - Little Listener").transform;
            root.SetParent(transform,false);
            fur=Coat(new Color(.055f,.235f,.25f));
            cream=Coat(new Color(1,.83f,.55f));
            ink=Coat(new Color(.012f,.027f,.045f));
            glow=Coat(Color.white);
            Shape(root,"Coat",fur,new(0,-.07f,0),new(.23f,.285f,.21f));
            Shape(root,"Bib",cream,new(0,-.091f,-.048f),new(.17f,.20f,.147f));
            Shape(root,"Face",fur,new(0,.054f,0),new(.335f,.278f,.257f));
            eyes=new GameObject("Blink").transform;
            eyes.SetParent(root,false);
            eyes.localPosition=new(0,.051f,0);
            for(int s=-1;s<=1;s+=2)
            {
                var ear=new GameObject("Ear").transform;
                ear.SetParent(root,false);
                ear.localPosition=new(.088f*s,.142f,0);
                if(s<0) left=ear; else right=ear;
                Shape(ear,"Tuft",fur,new(0,.082f,0),new(.09f,.242f,.073f));
                Shape(ear,"Inner ear",glow,new(0,.089f,-.019f),new(.049f,.17f,.045f));
                Shape(root,"Mask",cream,new(.058f*s,.043f,-.088f),new(.164f,.15f,.095f));
                Shape(eyes,"Eye",ink,new(.062f*s,0,-.128f),new(.068f,.082f,.039f));
                Shape(eyes,"Catchlight",cream,new(.062f*s-.009f,.016f,-.147f),Vector3.one*.017f);
                Shape(root,"Foot",ink,new(s*.055f,-.19f,-.027f),new(.067f,.055f,.09f));
                Shape(root,"Wing",fur,new(s*.117f,-.077f,-.016f),new(.06f,.135f,.11f),s*24);
            }
            Shape(root,"Nose",ink,new(0,.012f,-.14f),new(.038f,.025f,.02f));
            Shape(root,"Pulse",glow,new(0,-.094f,-.122f),Vector3.one*.055f);
            tail=Shape(root,"Plume",fur,new(.132f,-.14f,.097f),new(.12f,.31f,.114f),-54);
            Shape(tail,"Tip",glow,new(0,.38f,0),new(.8f,.29f,.82f));
        }
        void Respond(JObject e)
        {
            heard=(string)e["label"];
            pulse=2.6f;
            applied=link.Applied;
        }
        void LateUpdate()
        {
            var cam=Camera.main;
            if(!root || !cam || !link) return;
            float t=Time.unscaledTime;
            pulse=Mathf.Max(0,pulse-Time.unscaledDeltaTime);
            energy=Mathf.MoveTowards(energy,Mathf.Clamp01(link.Level*9),Time.unscaledDeltaTime*6);
            float lift=Mathf.Sin(t*2.4f);
            var tr=cam.transform;
            float depth=2.5f;
            root.position=cam.ViewportToWorldPoint(new Vector3(.785f,.35f+.014f*lift+.025f*energy,depth));
            WorldAnchor=root.position;
            root.localScale=Vector3.one*(depth*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)*.51f);
            root.rotation=tr.rotation*Quaternion.Euler(3*lift,13+6*Mathf.Sin(t),5*Mathf.Sin(t*1.7f)+pulse*3);
            float opening=link.Listening ? 17 : 49;
            left.localRotation=Quaternion.Euler(0,0,opening+lift*6-15*energy);
            right.localRotation=Quaternion.Euler(0,0,-opening+lift*4+14*energy);
            eyes.localScale=new(1,Mathf.Clamp(Mathf.Abs(Mathf.Repeat(t,4.35f)-.15f)*10,.05f,1),1);
            tail.localRotation=Quaternion.Euler(0,0,-54+12*lift);
            Color c=!link.AudioOnline ? Color.gray : pulse>0 ?
                (link.Applied>applied ? new Color(.35f,1,.6f) : new Color(1,.46f,.12f)) :
                link.Listening ? new Color(.08f,.85f,1) : new Color(.55f,.39f,.25f);
            glow.color=c;
            glow.SetColor("_EmissionColor",c*(.45f+energy*3+pulse*.48f));
        }
        void OnGUI()
        {
            if(!root || !link || Event.current.type!=EventType.Repaint) return;
            var label=pulse>0 && !string.IsNullOrEmpty(heard) ? heard.Replace('_',' ') :
                !link.AudioOnline ? "Echo offline" : link.Listening ? "F7   Listening" : "F7   Muted";
            GUI.Box(new Rect(Screen.width*.785f-72,Screen.height*.73f,144,26),label);
        }
        void OnDestroy()
        {
            if(link) link.OnSound-=Respond;
            if(root) Destroy(root.gameObject);
            foreach(var m in new[]{fur,ink,cream,glow}) if(m) Destroy(m);
        }
    }
}
