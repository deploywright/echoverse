using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    // Bind-space adaptation of Infinite by Lee Perry-Smith (CC BY 3.0).
    // See Documentation/ASSET_CREDITS.md for source and modifications.
    internal static class ValleyPortrait
    {
        public static Texture2D Iris()
        {
            const int size=256;
            var map=new Texture2D(size,size,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[size*size];
            for(int j=0;j<size;j++)
            for(int i=0;i<size;i++)
            {
                float x=(i+.5f)/size-.5f,y=(j+.5f)/size-.54f;
                float radius=Mathf.Sqrt(x*x+y*y)*4.96f;
                float a=Mathf.Atan2(y,x);
                float strands=.5f+.22f*Mathf.Sin(63*a+2*radius)+.12f*Mathf.Sin(157*a+4*radius)
                    +.15f*Mathf.Cos(99*a-6*radius);
                Color color=Color.Lerp(new Color(.71f,.57f,.5f),new Color(.88f,.84f,.765f),1-Mathf.Abs(x)*2);
                if(radius<1.04f)
                {
                    color=Color.Lerp(new Color(.12f,.17f,.16f),new Color(.37f,.49f,.43f),strands);
                    if(radius<.48f) color=new Color(.046f,.035f,.032f);
                    if(radius>.91f) color*=.48f;
                }
                color*=1-.35f*Mathf.SmoothStep(0,1,y*7+.12f);
                if((x+.051f)*(x+.051f)+(y-.048f)*(y-.048f)<.0007f) color=Color.white;
                color.a=1;
                pixels[j*size+i]=color;
            }
            map.SetPixels32(pixels);map.Apply(true,true);
            return map;
        }

        static Vector3 Fit(Vector3 p)
        {
            // Narrow the temple, square the jaw and shorten the nose. Align the scan
            // to the explorer's upright axis before weighting it to the head joint.
            float jaw=Mathf.Clamp01(1-Mathf.Abs(p.y-.25f)*.85f);
            float nose=Mathf.Clamp01((p.z-2.15f)*2.3f)*Mathf.Clamp01(1-Mathf.Abs(p.y-1.1f));
            return new Vector3((p.x-.071f)*(.0515f-.0018f*jaw),
                1.551f+.052f*p.y+.0016f*p.x,.066f+p.z*.052f-.004f*nose);
        }

        // Scatter tapered locks by triangle area, so the density does not
        // depend on tessellation. Use scan coordinates to separate ears and lips.
        // One-based tailoring slots correspond to VillageMarket.Ids.
        public static bool UsesCoif(int style) => style is 3 or 4 or 7 or 9 or 12 or 14;

        static void Groom(int style,Vector3[] v,int[] triangles,BoneWeight weight,List<Vector3> points,
            List<BoneWeight> weights,List<Vector2> uv,List<int>[] faces)
        {
            var rng=new System.Random(1809+style*71);
            float Next()=>(float)rng.NextDouble();
            for(int i=0;i<triangles.Length;i+=3)
            {
                Vector3 a=v[triangles[i]],b=v[triangles[i+1]],c=v[triangles[i+2]];
                var normal=Vector3.Cross(b-a,c-a);
                float area=normal.magnitude*.5f;
                normal.Normalize();
                if(area<1e-7f) continue;
                var center=(a+b+c)/3;
                if(center.y<-.87f || center.y>3.05f) continue;
                if(Vector3.Dot(normal,new Vector3(center.x,0,center.z))<0) normal=-normal;
                bool lipZone=center.z>1.88f && center.y>.22f && center.y<.93f && Mathf.Abs(center.x-.07f)<.86f;
                int samples=Mathf.FloorToInt(area*(lipZone?2400:style==0 && center.y<1?1080:style==0?650:285)+Next());
                for(int j=0;j<samples;j++)
                {
                    float u=Next(),t=Next();
                    if(u+t>1){u=1-u;t=1-t;}
                    var p=a+u*(b-a)+t*(c-a);
                    float x=Mathf.Abs(p.x-.07f),side=Mathf.Sign(p.x-.07f);
                    bool scalp=p.y>.63f && p.y<3 && p.z<.64f+Mathf.Clamp01(p.y-1.72f)*.93f
                        && (p.z<-.36f || p.y>2.02f || x<1.35f);
                    bool temple=x>1.16f && x<1.48f && p.z>.46f && p.z<.98f && p.y>.46f && p.y<2.72f;
                    bool beard=p.y>-.77f && p.y<.051f+x*.63f+Next()*.095f && p.z>.85f && p.z>1.71f-x*.48f
                        && (p.y<-.018f+.09f*x+.11f*Next() || x>.59f);
                    bool upperLip=p.y>.53f-.28f*x && p.y<.74f-.22f*x+Next()*.044f && x<.62f && p.z>2;
                    if(style!=0)
                    {
                        // Age- and role-accurate hairline, moustache, and beard variety across all 16 characters.
                        if(UsesCoif(style) || style is 2 or 8 or 13) beard=upperLip=false;
                        else if(style==6) beard=false;
                        else if(style is 5 or 11 or 16) beard &= x<.62f || p.y<-.22f;
                        if(style%3==0) temple &= p.y>1.35f;
                    }
                    if(!scalp && !temple && !beard && !upperLip) continue;
                    Vector3 root=Fit(p);
                    float taper=1;
                    if(beard || upperLip)
                    {
                        float margin=upperLip ? .79f-.22f*x-p.y : .16f+x*.63f-p.y;
                        if(!upperLip && x<.59f) margin=Mathf.Min(margin,.10f+.09f*x-p.y);
                        taper=.22f+.78f*Mathf.SmoothStep(0,1,margin/.21f);
                    }
                    float length=taper*(scalp?.031f:temple?.016f:upperLip?.0067f:.0115f)*(.56f+Next()*.71f);
                    if(style!=0 && beard) length *= (style is 1 or 10 or 15) ? 1.18f : (.64f+.29f*(style%5));
                    var direction=new Vector3(side*(upperLip?.98f:-.25f)+.54f*(Next()-.5f),-1,scalp?-.34f:0);
                    var end=root+(direction.normalized+normal*.27f)*length;
                    var mid=Vector3.Lerp(root,end,.44f)+normal*length*.17f;
                    Vector3 width=Vector3.Cross(direction,normal).normalized*(.00041f+Next()*.00087f)*(upperLip?.39f:beard?.55f:1)*taper;
                    int n=points.Count;
                    if(beard || upperLip) root-=normal*.00065f;
                    points.Add(root-width);points.Add(root+width);
                    points.Add(mid-width*.7f);points.Add(mid+width*.7f);points.Add(end);
                    for(int k=0;k<5;k++){weights.Add(weight);uv.Add(new Vector2(k%2,k*.25f));}
                    faces[Next()<.76f?7:10].AddRange(new[]{n,n+2,n+1,n+1,n+2,n+3,n+2,n+4,n+3});
                }
            }
        }

        public static Vector3[] Append(Mesh scan,int style,int head,List<Vector3> points,List<BoneWeight> weights,
            List<Vector2> uv,List<int>[] faces)
        {
            int first=points.Count;
            var v=scan.vertices;
            var tex=scan.uv;
            var indices=scan.triangles;
            var weight=new BoneWeight{boneIndex0=head,weight0=1};
            var lookup=new int[v.Length];
            int Vertex(int i)
            {
                if(lookup[i]!=0) return lookup[i];
                lookup[i]=points.Count;
                points.Add(Fit(v[i]));
                uv.Add(new Vector2(tex[i].x,1-tex[i].y));
                weights.Add(weight);
                return lookup[i];
            }
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                if((v[a].y+v[b].y+v[c].y)/3 < -1.14f) continue;
                faces[8].Add(Vertex(a));faces[8].Add(Vertex(b));faces[8].Add(Vertex(c));
            }

            // Project a curved eye surface onto the closed scan. Keep the upper
            // and lower rim constrained to its skin as the blink shape closes.
            Groom(style,v,indices,weight,points,weights,uv,faces);
            int firstEye=points.Count;
            var closed=new List<Vector3>();
            for(int side=-1;side<=1;side+=2)
            {
                float cx=side<0?-.526f:.682f,cy=side<0?1.704f:1.679f;
                var patch=new List<int>();
                for(int i=0;i<indices.Length;i+=3)
                {
                    var p=v[indices[i]];
                    if(Mathf.Abs(p.x-cx)<.6f && Mathf.Abs(p.y-cy)<.45f && p.z>1.36f) patch.Add(i);
                }
                float Depth(float x,float y,out Vector2 skin)
                {
                    float z=1.57f;
                    skin=default;
                    foreach(int index in patch)
                    {
                        var a=v[indices[index]];var b=v[indices[index+1]];var c=v[indices[index+2]];
                        float d=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y);
                        if(Mathf.Abs(d)<.0000001f) continue;
                        float u=((b.y-c.y)*(x-c.x)+(c.x-b.x)*(y-c.y))/d;
                        float t=((c.y-a.y)*(x-c.x)+(a.x-c.x)*(y-c.y))/d;
                        if(u<0 || t<0 || u+t>1) continue;
                        float dFace=u*a.z+t*b.z+(1-u-t)*c.z;
                        if(dFace<=z) continue;
                        z=dFace;
                        skin=u*tex[indices[index]]+t*tex[indices[index+1]]+(1-u-t)*tex[indices[index+2]];
                        skin.y=1-skin.y;
                    }
                    return z;
                }
                const int columns=36,rows=12;
                // The eyelid margins and cornea share one aperture. The upper lid
                // travels farther, meeting the lower one below the pupil centre.
                void Strip(int slot,int count,int column,int row,Vector3 open,Vector3 shut,Vector2 coord)
                {
                    int n=points.Count;
                    points.Add(open);
                    weights.Add(weight);
                    uv.Add(coord);
                    closed.Add(shut-open);
                    if(column==0 || row==0) return;
                    int k=n-count-1;
                    faces[slot].AddRange(new[]{k-1,n-1,n,n,k,k-1});
                }
                for(int layer=-1;layer<=1;layer++)
                for(int i=0;i<=columns;i++)
                {
                    float s=i*2f/columns-1;
                    float x=cx+s*.267f;
                    float mid=cy+.018f*s*side-.008f*s;
                    float arc=Mathf.Pow(Mathf.Max(0,1-s*s),.76f);
                    float low=mid-.064f*arc,high=mid+.088f*arc*(1-.13f*s*side);
                    float seam=mid-.032f*arc;
                    float seamDepth=Depth(x,seam,out _);
                    if(layer==0)
                    {
                        var shut=Fit(new Vector3(x,seam,seamDepth-.018f));
                        for(int j=0;j<=rows;j++)
                        {
                            float t=j/(float)rows;
                            float y=Mathf.Lerp(low,high,t);
                            float bulge=.009f+.047f*arc*Mathf.Sin(Mathf.PI*t);
                            var point=Fit(new Vector3(x,y,Depth(x,y,out _)+bulge));
                            Strip(9,rows,i,j,point,shut,new Vector2(.5f+(x-cx)/.55f+side*.016f,.5f+(y-cy)/.55f));
                        }
                        continue;
                    }
                    const int folds=5;
                    float edge=layer>0?high:low;
                    float span=(layer>0?.114f:.077f)*arc;
                    for(int j=0;j<=folds;j++)
                    {
                        float t=layer>0?j/(float)folds:1-j/(float)folds;
                        float y=edge+layer*span*t;
                        float z=Depth(x,y,out var coord);
                        float lift=arc*(.021f*(1-t)+.014f*Mathf.Sin(Mathf.PI*t))-.004f*t;
                        var open=Fit(new Vector3(x,y,z+lift));
                        float yClosed=Mathf.Lerp(seam,y,t);
                        var shut=Fit(new Vector3(x,yClosed,Depth(x,yClosed,out _)+lift));
                        Strip(8,folds,i,j,open,shut,coord);
                    }
                }
                // A tapered lash margin follows the upper fold through the blink.
                for(int i=0;i<=columns;i++)
                {
                    float s=i*2f/columns-1;
                    float x=cx+s*.267f;
                    float mid=cy+.018f*s*side-.008f*s;
                    float arc=Mathf.Pow(Mathf.Max(0,1-s*s),.76f);
                    float high=mid+.088f*arc*(1-.13f*s*side);
                    float seam=mid-.032f*arc;
                    for(int j=0;j<=1;j++)
                    {
                        float rise=(j-.22f)*.014f*arc;
                        float z=.026f*arc;
                        var open=Fit(new Vector3(x,high+rise,Depth(x,high,out _)+z));
                        var shut=Fit(new Vector3(x,seam+rise,Depth(x,seam,out _)+z));
                        Strip(7,1,i,j,open,shut,Vector2.zero);
                    }
                }
            }
            var delta=new Vector3[points.Count];
            closed.CopyTo(delta,firstEye);
            if(style>0)
            {
                // Deform skin, attached hair, open eye and closed eyelid in one space.
                // Taper at the neck and temples to retain the shared hat and collar fit.
                Vector3 Shape(Vector3 p)
                {
                    float Band(float center,float spread) => Mathf.SmoothStep(0,1,1-Mathf.Abs(p.y-center)/spread);
                    float jaw=Band(1.558f,.056f);
                    float cheek=Band(1.615f,.058f);
                    float eyes=Band(1.639f,.027f);
                    float nose=Band(1.607f,.034f)*Mathf.InverseLerp(.165f,.19f,p.z);
                    float mouth=Band(1.57f,.022f)*Mathf.InverseLerp(.14f,.18f,p.z);
                    p.x*=1+jaw*(style%4-1.5f)*.112f+cheek*((style*5)%7-3)*.034f
                        +eyes*(style%3-1)*.06f+nose*(style%5-2)*.11f;
                    p.z+=nose*((style*3)%7-3)*.0035f+jaw*(style%3-1)*.006f;
                    p.y+=eyes*((style*7)%5-2)*.0016f+mouth*(style%3-1)*.003f;
                    return p;
                }
                for(int i=first;i<points.Count;i++)
                {
                    var original=points[i];
                    points[i]=Shape(original);
                    if(i>=firstEye) delta[i]=Shape(original+delta[i])-points[i];
                }
            }
            return delta;
        }
    }
}
