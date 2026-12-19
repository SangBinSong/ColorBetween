using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Drawing=System.Drawing;
using Color=System.Drawing.Color;

namespace ColorBetween;

public sealed partial class MainWindow {
    void Tests(){
        var fit=Box(Text("나에게 맞는 보정 찾기",18,true),Note("기본 14문항 · 숫자가 안 보이면 ‘안 보임’을 선택하세요. 결과는 필터 설정에만 사용합니다."),
            Btn("숫자판 검사 시작",async()=>await Fit(),true),Text(fitReport));
        if(undo!=null)fit.Children.Add(Btn("검사 전으로 복원",()=>{
            s=undo;undo=null;pairIndex=0;fitReport="검사 전 설정으로 복원했습니다.";Rebuild();
        }));
        var body=Box(Card(fit),Card(Text("보정 효과 비교",18,true),Note("원본과 보정을 섞어 보여줍니다. 다른 색 한 칸을 고르세요."),
              Btn("색 구분 비교 검사",async()=>await Compare()),Text(trialReport)));
        if(s.preset!=0){
            left=new Image{MaxHeight=330};right=new Image{MaxHeight=330};
            var images=new Grid{ColumnSpacing=12};
            images.ColumnDefinitions.Add(new ColumnDefinition());images.ColumnDefinitions.Add(new ColumnDefinition());
            var after=Box(Text("보정 후",15,true),right);Grid.SetColumn(after,1);
            images.Children.Add(Box(Text("보정 전",15,true),left));images.Children.Add(after);
            body.Children.Add(Card(Text(names[s.preset]+" 시뮬레이션",18,true),images,
              Range("모의 색각 강도",s.severity,100,v=>{s.severity=v;Render();},0,10),
              Note("가상의 시야입니다. 이 강도는 실제 화면이나 검사에 적용되지 않습니다.")));
        }
        Body.Children.Add(body);
    }

    static Photo DrawPlate(int type,int id,int level,int digit,int flip,Settings settings){
        var s=settings.Copy();s.preset=type;s.amount=level;
        var filter=new Filter(s);var rng=Random.Shared;
        using var mask=new Drawing.Bitmap(480,480);
        using(var g=Drawing.Graphics.FromImage(mask)){
            using var font=new Drawing.Font("Arial",328,Drawing.FontStyle.Bold,Drawing.GraphicsUnit.Pixel);
            using var style=new Drawing.StringFormat{Alignment=Drawing.StringAlignment.Center,LineAlignment=Drawing.StringAlignment.Center};
            g.DrawString(digit.ToString(),font,Drawing.Brushes.Black,new Drawing.RectangleF(0,10,480,480),style);
        }
        var colors=Filter.Data.platePalettes[type][id];
        var palette=colors.SelectMany(rgb=>new[]{.68,.78,.88,.98,1.08}.Select(f=>{
            var c=Color.FromArgb(Filter.B(rgb[0]*f),Filter.B(rgb[1]*f),Filter.B(rgb[2]*f));
            return new Drawing.SolidBrush(level>0?filter.Apply(c):c);
        })).ToArray();
        using var bmp=new Drawing.Bitmap(480,480);
        using(var g=Drawing.Graphics.FromImage(bmp)){
            g.Clear(Color.FromArgb(239,239,235));
            g.SmoothingMode=Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var cells=new Dictionary<int,List<(float X,float Y,float R)>>();
            for(int i=0;i<12500;i++){
                float x=rng.NextSingle()*480,y=rng.NextSingle()*480,r=3+rng.NextSingle()*(i<1200?7:3);
                if((x-240)*(x-240)+(y-240)*(y-240)>(237-r)*(237-r))continue;
                int key=(int)(x/22)*32+(int)(y/22);
                bool ok=true;
                for(int a=-1;a<=1&&ok;a++)for(int b=-1;b<=1&&ok;b++)
                    if(cells.TryGetValue(key+a*32+b,out var spots))
                        foreach(var p in spots)if((x-p.X)*(x-p.X)+(y-p.Y)*(y-p.Y)<(r+p.R+1)*(r+p.R+1)){ok=false;break;}
                if(!ok)continue;
                if(!cells.ContainsKey(key))cells[key]=[];
                cells[key].Add((x,y,r));
                int inside=mask.GetPixel((int)x,(int)y).A>127?1:0;
                g.FillEllipse(palette[(inside^flip)*5+rng.Next(5)],x-r,y-r,r*2,r*2);
            }
        }
        foreach(var b in palette)b.Dispose();
        return Photo.FromBitmap(bmp);
    }
    sealed class Quiz {
        readonly ContentDialog dialog;
        readonly TextBlock prompt=Text("");
        readonly Image image=new(){Width=308,Height=308};
        readonly Border[] tiles=new Border[4];
        TaskCompletionSource<int> answer;
        bool closed;
        public Quiz(XamlRoot root,bool digits){
            var grid=new Grid{ColumnSpacing=8,RowSpacing=8,HorizontalAlignment=HorizontalAlignment.Center};
            int width=digits?5:2;
            for(int i=0;i<width;i++)grid.ColumnDefinitions.Add(new ColumnDefinition());
            for(int i=0;i<2;i++)grid.RowDefinitions.Add(new RowDefinition());
            for(int i=0;i<2*width;i++){
                int n=digits?(i+1)%10:i;
                var b=Btn(n.ToString(),()=>answer?.TrySetResult(n));
                if(!digits){
                    tiles[i]=new Border{Width=130,Height=94,CornerRadius=new CornerRadius(5)};
                    b.Content=tiles[i];b.Padding=new Thickness(3);
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b,$"{i+1}번");
                }else{b.Width=58;b.Height=42;}
                Grid.SetColumn(b,i%width);Grid.SetRow(b,i/width);grid.Children.Add(b);
            }
            var body=Box(prompt);
            if(digits)body.Children.Add(new Border{Child=image,CornerRadius=new CornerRadius(154),Width=308,Height=308});
            body.Children.Add(grid);
            body.Children.Add(Btn(digits?"안 보임":"구분 안 됨",()=>answer?.TrySetResult(-1)));
            dialog=new ContentDialog{XamlRoot=root,Title=digits?"원 안의 숫자를 고르세요":"다른 색 한 칸을 고르세요",Content=body,CloseButtonText="취소"};
            dialog.Closing+=(_,_)=>{closed=true;answer?.TrySetCanceled();};
            dialog.KeyDown+=(_,e)=>{
                int key=(int)e.Key;
                if(digits&&!e.KeyStatus.WasKeyDown&&((key>=48&&key<=57)||(key>=96&&key<=105))){
                    e.Handled=true;answer?.TrySetResult(key>=96?key-96:key-48);
                }
            };
        }
        public async Task Show(){await dialog.ShowAsync();}
        public void Hide(){if(!closed)dialog.Hide();}
        public Task<int> Ask(string info,Photo circle=null,Color[] colors=null){
            if(closed)throw new OperationCanceledException();
            prompt.Text=info;
            if(circle!=null)image.Source=circle.ImageSource();
            if(colors!=null)for(int i=0;i<4;i++){
                var c=colors[i];tiles[i].Background=new SolidColorBrush(Windows.UI.Color.FromArgb(255,c.R,c.G,c.B));
            }
            answer=new(TaskCreationOptions.RunContinuationsAsynchronously);return answer.Task;
        }
    }
    async Task RunQuiz(bool digits,Func<Quiz,Task> run){
        if(dialogActive)return;
        dialogActive=true;host.Invalidate();
        var q=new Quiz(Root.XamlRoot,digits);
        var shown=q.Show();
        try{await run(q);}
        catch(OperationCanceledException){}
        catch(Exception e){Notify(e.Message);}
        finally{q.Hide();await shown;dialogActive=false;Build();}
    }
    static bool Candidate(int[] misses,out int type){
        int[] order=[1,2,3];order=order.OrderByDescending(i=>misses[i]).ToArray();
        type=order[0];return misses[type]-misses[order[1]]>=2;
    }
    Task Fit()=>RunQuiz(true,async q=>{
        int prev=-1;
        async Task<bool> Ask(int type,int id,int level,int flip,string title){
            int d;do d=Random.Shared.Next(10);while(d==prev);prev=d;
            return await q.Ask(title,DrawPlate(type,id,level,d,flip,s))==d;
        }
        var deck=(from type in Enumerable.Range(1,3) from id in Enumerable.Range(0,4) select (type,id)).OrderBy(_=>Random.Shared.Next()).ToList();
        deck.Insert(0,(0,0));deck.Insert(8,(0,1));
        var missed=new List<int>[] {[],[],[],[]};
        void Report(string msg){fitReport=msg;Notify(msg);}
        for(int i=0;i<deck.Count;i++){
            var (t,id)=deck[i];
            if(!await Ask(t,id,0,t==0?0:id%2,$"색 조합 확인   {i+1} / 14"))missed[t].Add(id);
        }
        var errors=missed.Select(l=>l.Count).ToArray();
        if(errors[0]!=0){Report("확인 문항에서 오류가 있어 기존 설정을 유지합니다.");return;}
        if(errors.Sum()==0){
            undo=s.Copy();s.amount=0;if(s.preset==0)s.preset=2;Save();
            Report("14문항 모두 정답 · 보정을 끄고 저장했습니다.");return;
        }
        var stats=string.Join("   ",Enumerable.Range(1,3).Select(i=>$"{names[i]} {4-errors[i]}/4"));
        if(!Candidate(errors,out int candidate)){Report("유형이 뚜렷하지 않아 기존 설정을 유지합니다. "+stats);return;}
        async Task<int[]> Stage(string title,params int[] levels){
            var score=new int[101];var questions=new List<(int id,int level,int flip)>();
            foreach(int id in missed[candidate]){
                int flip=Random.Shared.Next(2);foreach(var level in levels)questions.Add((id,level,flip));
            }
            int n=0;
            foreach(var item in questions.OrderBy(_=>Random.Shared.Next()))
                if(await Ask(candidate,item.id,item.level,item.flip,$"{title}   {++n} / {questions.Count}"))score[item.level]++;
            return score;
        }
        int[] scores=await Stage("보정 강도 비교",0,50,100);
        int power=new[]{50,100}.FirstOrDefault(x=>scores[x]>=scores[0]+2);
        if(power==0){Report("뚜렷한 개선이 없어 설정을 유지합니다. "+stats);return;}
        int[] verify=await Stage("새 숫자로 재확인",0,power);
        if(verify[power]<verify[0]+2){Report("재검사에서 개선이 반복되지 않아 기존 설정을 유지합니다.");return;}
        undo=s.Copy();s.preset=candidate;s.amount=power;mode=1;
        Report($"{names[candidate]} {power}% 선택 · 원본 {verify[0]}/{errors[candidate]} → 보정 {verify[power]}/{errors[candidate]}. 저장하고 적용을 눌러주세요.");
    });
    static async Task<bool> Odd(Quiz q,Color a,Color b,string title){
        int odd=Random.Shared.Next(4);
        int n=await q.Ask(title,null,Enumerable.Range(0,4).Select(i=>i==odd?a:b).ToArray());
        return n==odd;
    }
    Task FindMinimum()=>RunQuiz(false,async q=>{
        var p=s.list[pairIndex];var a=Pair.Parse(p.a);var b=Pair.Parse(p.b);
        if(a==b){Notify("서로 다른 두 색을 고르세요.");return;}
        int low=0,high=-1,level=0;
        var cfg=s.Copy();cfg.list=[cfg.list[pairIndex]];
        while(true){
            cfg.list[0].strength=level;var filter=new Filter(cfg);int score=0;
            for(int i=0;i<5;i++){
                if(Random.Shared.Next(2)==0)(a,b)=(b,a);
                if(await Odd(q,filter.Apply(a),filter.Apply(b),$"최소 강도 찾기   {i+1} / 5"))score++;
            }
            if(score>=4)high=level;else low=level;
            if(high>=0&&high-low<=5){p.strength=high;Notify($"확인한 최저 통과 강도 {high}%");return;}
            if(level==100&&high<0){Notify("통과한 강도가 없어 기존 설정을 유지합니다.");return;}
            level=high<0?(level==0?10:Math.Min(100,level*2)):5*((high+low)/10);
        }
    });
    static (Color,Color)[] Pairs(Settings s){
        if(s.preset==0)return [(Pair.Parse(s.list[0].a),Pair.Parse(s.list[0].b))];
        var list=new List<(Color,Color)>();
        for(int n=0;n<6;n++){
            bool tritan=s.preset==3;
            var a=tritan?Color.FromArgb(90+16*n,108+11*n,178+10*n):Color.FromArgb(120+19*n,62+12*n,60+12*n);
            var target=Filter.Sim(a,s.preset,100);var b=a;int best=int.MaxValue;
            for(int x=25;x<=235;x+=3)for(int z=15;z<=190;z+=3){
                var c=tritan?Color.FromArgb(x,z,Math.Max(35,a.B-105)):Color.FromArgb(35+5*n,x,z);
                if(!tritan&&x<c.R+6)continue;
                var sim=Filter.Sim(c,s.preset,100);
                int r=target.R-sim.R,g=target.G-sim.G,blue=target.B-sim.B,dist=r*r+g*g+blue*blue;
                if(dist<best){best=dist;b=c;}
            }
            list.Add((a,b));
        }
        return list.ToArray();
    }
    Task Compare()=>RunQuiz(false,async q=>{
        var filter=new Filter(s);var pairs=Pairs(s);
        if(s.preset==0)pairs[0]=(Pair.Parse(s.list[pairIndex].a),Pair.Parse(s.list[pairIndex].b));
        if(!pairs.Any(p=>filter.Apply(p.Item1)!=p.Item1||filter.Apply(p.Item2)!=p.Item2)){
            trialReport="현재 검사 색쌍은 보정 전후가 같습니다.";Notify(trialReport);return;
        }
        int n=0;int count=s.preset==0?6:12;
        var scores=new int[2];var skips=new int[2];var wins=new int[pairs.Length];
        var items=from i in Enumerable.Range(0,count) from side in new[]{0,1} select (i,side);
        foreach(var (i,side) in items.OrderBy(_=>Random.Shared.Next())){
            int index=i%pairs.Length;var (a,b)=pairs[index];
            if(i/pairs.Length%2==1)(a,b)=(b,a);
            if(side==1){a=filter.Apply(a);b=filter.Apply(b);}
            int odd=Random.Shared.Next(4);
            int answer=await q.Ask($"색 구분 비교   {++n} / {count*2}",null,Enumerable.Range(0,4).Select(j=>j==odd?a:b).ToArray());
            if(answer==odd){scores[side]++;wins[index]+=side==1?1:-1;}
            if(answer<0)skips[side]++;
        }
        trialReport=$"원본 {scores[0]}/{count} → 보정 {scores[1]}/{count}  ·  구분 안 됨 {skips[0]} → {skips[1]}회\n정답 증가 {wins.Count(x=>x>0)}쌍 · 감소 {wins.Count(x=>x<0)}쌍";
        Notify(trialReport);
    });
}
