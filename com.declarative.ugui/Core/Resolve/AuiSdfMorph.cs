// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;

namespace Armagan.AUI.Core
{
    /// <summary>Native presentation encodes geometry in the existing Image colour
    /// animation. Alpha remains independent. Materials contain immutable endpoints.</summary>
    public sealed class AuiSdfMorph
    {
        public AuiBox From,To;
        public float Min1,Max1,Min2,Max2;
        static readonly string[] Names={"border-radius","border-width","border2-width"};
        static readonly string[] States={"normal","hover","pressed","selected","disabled"};
        public static bool IsProperty(string name)=>Names.Contains(name);
        public static bool Uses(AuiResolvedStyle s)=>s.States.Values.Any(d=>d.Keys.Any(IsProperty));

        static AuiBox BaseRadii(AuiResolvedStyle s)
        {
            if(s.Has("border-radius")&&AuiSdfStyle.TryRadii(s.Get("border-radius"),out var radii))return radii;
            return new AuiBox{Top=s.Radius,Right=s.Radius,Bottom=s.Radius,Left=s.Radius,IsSet=true};
        }
        static AuiBox Radii(AuiResolvedStyle s,string state)
        {
            string value=s.GetState(state,"border-radius");
            return value!=null&&AuiSdfStyle.TryRadii(value,out var r)?r:BaseRadii(s);
        }
        static float Width(AuiResolvedStyle s,string state,string property,string color)
        {
            var raw=s.GetState(state,property);
            return raw!=null&&AuiLength.TryParse(raw,out var l)?l.Value:s.Length(property).Resolve(0,s.Has(color)?1:0);
        }
        static float W1(AuiResolvedStyle s,string state)=>Width(s,state,"border-width","border");
        static float W2(AuiResolvedStyle s,string state)=>Width(s,state,"border2-width","border2-color");
        static float[] Vector(AuiBox r)=>new[]{r.Top,r.Right,r.Bottom,r.Left};
        static bool Same(AuiBox a,AuiBox b)=>a.Top==b.Top&&a.Right==b.Right&&a.Bottom==b.Bottom&&a.Left==b.Left;

        // Choose the farthest pair, including normal, in four-dimensional radius space.
        // Intermediate states may lie anywhere on that segment, not on a second axis.
        public static bool TryCreate(AuiResolvedStyle s,out AuiSdfMorph plan)
        {
            plan=null;
            if(!Uses(s))return false;
            var radii=States.Select(k=>Radii(s,k)).ToArray();
            int a=0,b=0;double longest=0;
            for(int i=0;i<radii.Length;i++)for(int j=i+1;j<radii.Length;j++)
            {
                var x=Vector(radii[i]);var y=Vector(radii[j]);double d=0;
                for(int k=0;k<4;k++){double delta=(double)x[k]-y[k];d+=delta*delta;}
                if(d>longest){longest=d;a=i;b=j;}
            }
            var p=new AuiSdfMorph{From=radii[a],To=radii[b],
                Min1=States.Min(k=>W1(s,k)),Max1=States.Max(k=>W1(s,k)),
                Min2=States.Min(k=>W2(s,k)),Max2=States.Max(k=>W2(s,k))};
            foreach(var value in radii)if(!p.TryWeight(value,out _))return false;
            plan=p;return true;
        }
        bool TryWeight(AuiBox value,out float weight)
        {
            weight=0;
            if(Same(From,To))return Same(From,value);
            var a=Vector(From);var b=Vector(To);var v=Vector(value);
            int axis=0;for(int i=1;i<4;i++)if(Math.Abs(b[i]-a[i])>Math.Abs(b[axis]-a[axis]))axis=i;
            weight=(v[axis]-a[axis])/(b[axis]-a[axis]);
            if(weight<-.00001f||weight>1.00001f)return false;
            for(int i=0;i<4;i++)
                if(Math.Abs(a[i]+(b[i]-a[i])*weight-v[i])>.0001f)return false;
            weight=Math.Max(0,Math.Min(1,weight));return true;
        }
        static float Normalize(float x,float lo,float hi)=>hi>lo?(x-lo)/(hi-lo):0;
        public float[] State(AuiResolvedStyle s,string key)
        {
            if(!TryWeight(Radii(s,key),out var t))throw new InvalidOperationException("Non-collinear procedural state radii.");
            return new[]{t,Normalize(W1(s,key),Min1,Max1),Normalize(W2(s,key),Min2,Max2)};
        }
    }
}
