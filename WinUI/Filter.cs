using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Reflection;

internal static class Program
{
    public static Stream Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
    public static string TextResource(string name) { using var reader = new StreamReader(Resource(name)); return reader.ReadToEnd(); }
}

namespace ColorBetween {
public class Pair
{
    public string a {get;set;}="#ae6348";
    public string b {get;set;}="#848047";
    public int strength {get;set;}
    public int radius {get;set;}=55;
    public int mode {get;set;}
    public static Color Parse(string s) => Color.FromArgb(255, Color.FromArgb(Convert.ToInt32(s.Substring(1),16)));
}
public class Optics
{
    public int[][] cuts {get;set;}=[[485,20,25],[560,32,85],[650,18,15]];
    public int shift {get;set;}=12;
    public bool limited {get;set;}=true;

    public double Transmission(double n) => cuts.Aggregate(1.0,(t,c)=>t*(1-c[2]/100d*Math.Exp(-4*Math.Log(2)*Math.Pow((n-c[0])/c[1],2))));
    public double[] Solve(int type)
    {
        var sp = Filter.Data.spectra;
        var A=new double[9];var F=new double[9];
        double mix=shift/20d,ratio=.96*sp.Sum(x=>x[4])/sp.Sum(x=>x[5]);
        double S(int i) => i<0||i>=sp.Length ? 0 : sp[i][6];
        for(int i=0;i<sp.Length;i++){
            var v=sp[i];double t=Transmission(v[0]), j=i-shift/5d;
            int lo=(int)Math.Floor(j);double frac=j-lo;
            double[] obs=[type==1?(1-mix)*v[4]+mix*ratio*v[5]:v[4],
              type==2?(1-mix)*v[5]+mix*v[4]/ratio:v[5],type==3?S(lo)*(1-frac)+S(lo+1)*frac:v[6]];
            for(int a=0;a<9;a++){
                double h=obs[a/3]*v[a%3+1]*5;A[a]+=h;F[a]+=h*t;
            }
        }
        foreach(var arr in new[]{A,F})for(int i=0;i<9;i+=3){
            double total=arr[i]+arr[i+1]+arr[i+2];
            for(int k=i;k<i+3;k++)arr[k]/=total;
        }
        // Regularized least squares, identical to the 0.1 HTML reference.
        double[,] rows=new double[3,6];
        for(int i=0;i<3;i++)for(int j=0;j<6;j++){
            var x=j<3?A:F;
            for(int a=0;a<9;a+=3)rows[i,j]+=A[a+i]*x[a+j%3];
            if(i==j%3)rows[i,j]+=.012;
        }
        for(int i=0;i<3;i++){
            double pivot=rows[i,i];
            for(int k=0;k<6;k++)rows[i,k]/=pivot;
            for(int j=0;j<3;j++)if(i!=j){
                double factor=rows[j,i];
                for(int k=0;k<6;k++)rows[j,k]-=factor*rows[i,k];
            }
        }
        return Enumerable.Range(0,9).Select(i=>rows[i/3,i%3+3]).ToArray();
    }
}
public class Settings
{
    public int version {get;set;}=3;
    public List<Pair> list {get;set;}=[new Pair()];
    public int preset {get;set;}=2;
    public int amount {get;set;}=35;
    public Optics opt {get;set;}=new();
    public int severity {get;set;}=70;
    public bool Active => preset==0?list.Any(p=>p.strength>0):amount>0;
    public string Json()=>JsonSerializer.Serialize(this,new JsonSerializerOptions{IgnoreReadOnlyProperties=true});
    public Settings Copy()=>Read(Json());
    public static Settings Read(string text){
        if(text.Length>50000)throw new InvalidDataException();
        var s=JsonSerializer.Deserialize<Settings>(text);
        bool Valid(string c)=>c!=null&&System.Text.RegularExpressions.Regex.IsMatch(c,"^#[a-fA-F0-9]{6}$");
        if(s==null||s.version is <1 or >3||s.preset is <0 or >3||s.amount is <0 or >100||
           s.severity is <0 or >100||s.severity%10!=0||s.opt==null||s.opt.shift is <0 or >19||
           s.opt.cuts?.Length!=3||s.opt.cuts.Any(c=>c?.Length!=3||c[0] is <400 or >750||c[1] is <10 or >80||c[2] is <0 or >100)||
           s.list==null||s.list.Count is <1 or >12||s.list.Any(p=>p==null||!Valid(p.a)||!Valid(p.b)||p.mode is <0 or >5||p.radius is <5 or >140||p.strength is <0 or >100))
            throw new InvalidDataException("설정 파일의 값을 확인하세요.");
        if(s.version==1)s.preset=0;
        s.version=3;return s;
    }
}
public record ModelData(double[][] model,double[][] spectra,int[][][][] platePalettes);
public class Filter
{
    public static readonly ModelData Data=JsonSerializer.Deserialize<ModelData>(global::Program.TextResource("data"));
    static readonly double[] lin=Enumerable.Range(0,256).Select(i=>i/255d).Select(x=>x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4)).ToArray();
    static readonly byte[] gamma=Enumerable.Range(0,65536).Select(i=>i/65535d).Select(x=>B(255*(x<=.0031308?12.92*x:1.055*Math.Pow(x,1/2.4)-.055))).ToArray();
    public static byte B(double n)=>(byte)Math.Clamp(Math.Round(n),0,255);
    static byte Encode(double x)=>gamma[(int)Math.Round(Math.Clamp(x,0,1)*65535)];
    static readonly (int center,int width)[][] Bands=[[],[(355,25),(108,53)],[(115,59),(5,19)],[(222,48),(55,28)]];
    readonly Settings s;
    readonly double[] m;
    readonly (Color a,Color b,Pair p)[] rules;
    public Filter(Settings settings){
        s=settings;m=s.opt.Solve(s.preset);rules=s.list.Where(p=>p.strength>0).Select(p=>(Pair.Parse(p.a),Pair.Parse(p.b),p)).ToArray();
    }
    static Color Matrix(Color c,double[] matrix,double k){
        double x=lin[c.R],y=lin[c.G],z=lin[c.B];
        byte Row(int i,double v)=>Encode(v+k*(matrix[i]*x+matrix[i+1]*y+matrix[i+2]*z-v));
        return Color.FromArgb(Row(0,x),Row(3,y),Row(6,z));
    }
    public static Color Sim(Color c,int type,int sev)=>Matrix(c,Data.model[(type-1)*11+sev/10],1);
    public Color Apply(Color c){
        if(s.preset==0)return Custom(c);
        int r=c.R,g=c.G,b=c.B,hi=Math.Max(r,Math.Max(g,b)),d=hi-Math.Min(r,Math.Min(g,b));
        if(d==0||s.amount==0)return c;
        double k=s.amount/100d;
        if(s.opt.limited){
            if(d<=12)return c;
            double h=60*(hi==r?(g-b)/(double)d:hi==g?2+(b-r)/(double)d:4+(r-g)/(double)d);
            if(h<0)h+=360;
            double w=0;
            foreach(var (center,width) in Bands[s.preset]){
                double dif=Math.Abs(h-center),t=Math.Min(dif,360-dif)/width;
                if(t<1)w=Math.Max(w,(1-t*t)*(1-t*t));
            }
            if(w==0)return c;
            k*=w*Math.Min(1,(d-12)/46d);
        }
        return Matrix(c,m,k);
    }
    Color Custom(Color c){
        double u=0,v=0,w=0;
        double Weight(Color a,int radius){
            double x=c.R-a.R,y=c.G-a.G,z=c.B-a.B,t=1-(x*x+y*y+z*z)/(radius*radius);
            return t>0?t*t:0;
        }
        foreach(var (a,b,p) in rules){
            double f=p.strength/100d;
            if(p.mode==5){double l=(c.R-c.G)*.4*f;u+=l;v+=l;w+=l;continue;}
            double d=(Weight(a,p.radius)-Weight(b,p.radius))*f;
            if(p.mode<2){double k=p.mode==0?d:-d;u-=12*k;v-=7*k;w+=104*k;}
            else if(p.mode<4){double k=p.mode==2?75*d:-75*d;u+=k;v+=k;w+=k;}
            else{double k=Math.Min(0,d)*.65;u+=c.R*k;v+=c.G*k;w+=c.B*k;}
        }
        double Limit(double value,double delta,double max)=>delta==0?1:Math.Min(1,Math.Min(max/Math.Abs(delta),(delta>0?255-value:-value)/delta));
        double scale=Math.Min(Limit(c.R,u,65),Math.Min(Limit(c.G,v,65),Limit(c.B,w,104)));
        return Color.FromArgb(B(c.R+u*scale),B(c.G+v*scale),B(c.B+w*scale));
    }
    public byte[] Table(){
        byte[] bytes=new byte[65*65*65*4];
        Parallel.For(0,65,b=>{
            int i=b*65*65*4;
            for(int g=0;g<=64;g++)for(int r=0;r<=64;r++){
                var c=Apply(Color.FromArgb(B(r*255/64d),B(g*255/64d),B(b*255/64d)));
                bytes[i++]=c.R;bytes[i++]=c.G;bytes[i++]=c.B;bytes[i++]=255;
            }
        });return bytes;
    }
}
}
