using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Storage.Pickers;
using WinRT.Interop;
using Drawing=System.Drawing;

namespace ColorBetween;

public sealed partial class MainWindow {
    void Custom(StackPanel panel){
        pairIndex=Math.Clamp(pairIndex,0,s.list.Count-1);
        var p=s.list[pairIndex];
        panel.Children.Add(Choice(s.list.Select((a,i)=>$"{i+1}  ·  {a.a}  /  {a.b}").ToArray(),pairIndex,i=>{pairIndex=i;Build();},"색쌍"));
        panel.Children.Add(Row(Btn("추가",()=>{
            if(s.list.Count>=12){Notify("최대 12쌍을 등록할 수 있습니다.");return;}
            s.list.Add(new Pair());pairIndex=s.list.Count-1;targetB=false;Rebuild();
        }),Btn("삭제",()=>{s.list.RemoveAt(pairIndex);if(s.list.Count==0)s.list.Add(new Pair());Rebuild();})));
        panel.Children.Add(Note("사진에서 "+(targetB?"B":"A")+" 색을 누르거나 아래 색상 값을 입력하세요."));
        var colors=Row();
        foreach(bool first in new[]{true,false}){
            var input=new TextBox{Header=first?"A 색상":"B 색상",Text=first?p.a:p.b,MaxLength=7,Width=116};
            input.GotFocus+=(_,_)=>targetB=!first;
            input.LostFocus+=(_,_)=>{
                if(!System.Text.RegularExpressions.Regex.IsMatch(input.Text,"^#[A-Fa-f0-9]{6}$")){input.Text=first?p.a:p.b;return;}
                if(input.Text==(first?p.a:p.b))return;
                if(first)p.a=input.Text;else p.b=input.Text;Changed();
            };
            colors.Children.Add(input);
        }
        panel.Children.Add(colors);
        panel.Children.Add(Choice(["파랑 / 노랑","노랑 / 파랑","밝게 / 어둡게","어둡게 / 밝게","B만 감쇠","전체 밝기 변환"],p.mode,i=>{p.mode=i;Changed();},"보정 방식"));
        panel.Children.Add(Range("강도",p.strength,100,v=>{p.strength=v;Changed();}));
        panel.Children.Add(Range("주변 색 범위",p.radius,140,v=>{p.radius=v;Changed();},5,1,""));
        panel.Children.Add(Btn("최소 강도 찾기",async()=>await FindMinimum()));
        panel.Children.Add(Btn("현재 색쌍 검증",async()=>await Compare()));
    }
    void Advanced(){
        var cfg=s.opt;var matrixView=Text("");
        var chart=new Polyline{Stroke=new SolidColorBrush(Windows.UI.Color.FromArgb(255,52,151,211)),StrokeThickness=2.5};
        void Plot(){
            var pts=new PointCollection();
            for(int n=390;n<=780;n+=2)pts.Add(new Windows.Foundation.Point(n-390,5+108*(1-cfg.Transmission(n))));
            chart.Points=pts;RefreshMatrix();
        }
        Plot();
        var plot=new Canvas{Width=390,Height=120};plot.Children.Add(chart);
        var controls=Box(Text("가상 렌즈 투과율",18,true),Note(s.preset==0?"직접 지정 모드에서는 노치 보정이 적용되지 않습니다.":"그래프가 낮은 구간일수록 해당 파장의 빛을 더 많이 줄입니다."),
            new Viewbox{Child=plot,MaxHeight=160},Note("390 nm                       585 nm                       780 nm"));
        for(int i=0;i<3;i++){
            var fields=new Grid{ColumnSpacing=6};
            for(int j=0;j<3;j++){
                int row=i,col=j;
                fields.ColumnDefinitions.Add(new ColumnDefinition());
                var input=new NumberBox{
                    Header=i==0?new[]{"중심 nm","폭 nm","감쇠 %"}[j]:null,
                    Minimum=new[]{400,10,0}[j],Maximum=new[]{750,80,100}[j],Value=cfg.cuts[i][j],
                    SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Compact
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(input,$"노치 {i+1} "+new[]{"중심 파장","폭","감쇠"}[j]);
                input.ValueChanged+=(_,e)=>{
                    if(double.IsNaN(e.NewValue)){input.Value=cfg.cuts[row][col];return;}
                    cfg.cuts[row][col]=(int)Math.Round(e.NewValue);input.Value=cfg.cuts[row][col];Plot();Changed();
                };
                Grid.SetColumn(input,j);fields.Children.Add(input);
            }
            controls.Children.Add(fields);
        }
        controls.Children.Add(Range("원추세포 모델 변화량",cfg.shift,19,x=>{cfg.shift=x;RefreshMatrix();Changed();},0,1," nm"));
        controls.Children.Add(Btn("노치 초기화",()=>{s.opt=new Optics();Rebuild();}));


        void RefreshMatrix(){
            var m=cfg.Solve(s.preset);
            matrixView.Text=string.Join("\n",Enumerable.Range(0,3).Select(i=>string.Join("   ",m.Skip(3*i).Take(3).Select(x=>x.ToString("0.0000")))));
        }
        RefreshMatrix();matrixView.FontFamily=new FontFamily("Consolas");
        Columns(Card(controls),Box(Card(Text("설정 파일",17,true),Note("이전 버전의 JSON 파일도 사용할 수 있습니다."),Row(Btn("불러오기",async()=>await FileSettings(false)),Btn("내보내기",async()=>await FileSettings(true)))),
          Card(Text("선형 RGB 변환",16,true),matrixView,Note("참조 LCD와 가상의 감도 모델을 사용합니다. 개인별 측정값이 아닙니다."))));
    }
    async Task FileSettings(bool write){
        try{
            if(write){
                var p=new FileSavePicker{SuggestedFileName="ColorBetween"};
                InitializeWithWindow.Initialize(p,WindowNative.GetWindowHandle(this));p.FileTypeChoices.Add("JSON",new[]{".json"});
                var output=await p.PickSaveFileAsync();
                if(output!=null){File.WriteAllText(output.Path,s.Json());Notify("파일을 저장했습니다.");}
            }else{
                var p=new FileOpenPicker();InitializeWithWindow.Initialize(p,WindowNative.GetWindowHandle(this));p.FileTypeFilter.Add(".json");
                var input=await p.PickSingleFileAsync();if(input==null)return;
                if(new FileInfo(input.Path).Length>50000)throw new InvalidDataException("파일 크기를 확인하세요.");
                s=Settings.Read(File.ReadAllText(input.Path));undo=null;Rebuild();Notify("설정을 불러왔습니다.");
            }
        }catch(Exception e){Notify(e.Message);}
    }
    void Help(){
        Body.Children.Add(Box(
            Card(Text("1   보정 선택",18,true),Text("숫자판에서 보이는 숫자를 고르세요. 기본 14문항을 모두 맞히면 보정이 꺼집니다. 이 검사는 필터 설정용으로만 사용하세요.")),
            Card(Text("2   내 화면에서 확인",18,true),Text("사진을 선택해 원본과 보정을 비교하세요. 모니터를 선택한 뒤 10초 미리보기로 확인합니다. 저장하고 적용하면 설정 창이 트레이로 숨겨집니다.")),
            Card(Text("3   끄고 다시 켜기",18,true),Text("Ctrl + Alt + F8로 전환합니다. 트레이 아이콘을 두 번 누르면 필터가 꺼지고 설정으로 돌아옵니다. 새 프레임이 5초 동안 없으면 자동 해제됩니다.")),
            Card(Text("색 사이   ·   WinUI 3 미리보기",16,true),Note("SDR 화면을 대상으로 합니다. HDR, 보호 영상, 독점 전체 화면 게임에서는 화면이 다르게 표시될 수 있습니다. 화면은 로컬에서 처리합니다. 프로그램을 다시 시작하면 필터는 꺼져 있습니다."),
            Note("게임 · SuperTuxKart development team, CC BY-SA 3.0  /  인물 · Wendelin Jacober, CC0  /  기구 · oomlout, CC BY-SA 2.0. 상세 출처는 NOTICE.md에 있습니다."),Btn("앱 완전히 종료",Quit))));
    }
}
