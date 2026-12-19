using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Automation;
using Windows.Graphics;
using Windows.Storage.Pickers;
using System.Collections.Generic;
using Drawing=System.Drawing;
using WinRT.Interop;

namespace ColorBetween;

public sealed partial class MainWindow : Window {
    readonly string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ColorBetween","settings.json");
    readonly ScreenHost host;
    Settings s=new(),undo;
    int page,mode=1,sampleIndex,pairIndex;bool closing,busy,targetB;
    readonly Microsoft.UI.Xaml.Media.Imaging.WriteableBitmap[] thumbs= new Microsoft.UI.Xaml.Media.Imaging.WriteableBitmap[4];
    Photo photo=Photo.Sample(0);
    readonly string[] names=["직접 지정","적색약","녹색약","청황색약"];
    readonly string[] pageNames=["화면 보정","검사와 비교","고급 설정","사용 안내"];
    CancellationTokenSource rendering;
    Image view,left,right;
    TextBlock caption;
    Grid split;
    FrameworkElement second;
    string fitReport="",trialReport="";
    bool dialogActive;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetDpiForWindow(IntPtr hwnd);
    public MainWindow(){
        InitializeComponent();
        ExtendsContentIntoTitleBar=true;SetTitleBar(TitleArea);
        var display=Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id,Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
        var area=display.WorkArea;
        double scale=GetDpiForWindow(WindowNative.GetWindowHandle(this))/96d;
        int w=Math.Min((int)(1220*scale),area.Width-24),h=Math.Min((int)(830*scale),area.Height-24);
        AppWindow.MoveAndResize(new RectInt32(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h));
        if(AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p){p.PreferredMinimumWidth=650;p.PreferredMinimumHeight=540;}
        host=new ScreenHost(Notify,Open,()=>AppWindow.Hide(),Quit,App.Test);
        host.ScreensChanged=Monitors;Monitors();
        Monitor.SelectionChanged+=(_,_)=>host.Invalidate();
        StopButton.Click+=(_,_)=>{host.Invalidate();Notify("필터 꺼짐");};
        ApplyButton.Click+=async(_,_)=>await Apply(false);
        PreviewButton.Click+=async(_,_)=>await Apply(true);
        Nav.SelectionChanged+=(_,e)=>{
            if(e.SelectedItem is NavigationViewItem item){page=int.Parse((string)item.Tag);Build();Scroll.ChangeView(null,0,null,true);}
        };
        Body.SizeChanged+=(_,_)=>ArrangeCards();
        Dock.SizeChanged+=(_,_)=>ArrangeCards();
        Root.KeyDown+=(_,e)=>{
            if(e.Key==Windows.System.VirtualKey.Space&&!dialogActive&&page==0&&FocusManager.GetFocusedElement(Root.XamlRoot) is not Control){
                if(view!=null)view.Source=photo.ImageSource();
            }
        };
        Root.KeyUp+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Space&&!dialogActive&&page==0)Render();};
        AppWindow.Closing+=(_,e)=>{if(!closing&&!App.Test){e.Cancel=true;AppWindow.Hide();}};
        Closed+=(_,_)=>{rendering?.Cancel();host.Dispose();};
        Root.Loaded+=async(_,_)=>{
            if(!App.Test&&File.Exists(path)){
                try{s=Settings.Read(File.ReadAllText(path));}
                catch{Notify("이전 설정을 읽지 못해 기본값으로 시작했습니다.");}
            }
            Nav.SelectedItem=Nav.MenuItems[0];
            if(!host.Available&&!App.Test)Notify("단축키를 사용할 수 없습니다. 기존 앱을 트레이에서 종료하고 다시 실행하세요.");
            if(App.Test)await Verify();
        };
    }
    void Monitors(){Monitor.ItemsSource=new[]{"모든 모니터"}.Concat(ScreenHost.Screens()).ToArray();Monitor.SelectedIndex=0;}
    void Open(){AppWindow.Show();Activate();}
    void Quit(){closing=true;Close();}
    void Notify(string text){Notice.Message=text;Notice.IsOpen=true;}
    void Save(){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path+".new",s.Json());File.Move(path+".new",path,true);
    }
    async Task Apply(bool preview){
        if(busy)return;
        if(s.Active&&!host.Available){Notify("단축키를 등록하지 못했습니다. 이전 버전을 종료하고 다시 시작하세요.");return;}
        try{
            busy=true;Root.IsHitTestVisible=false;UpdateButtons();
            int index=Monitor.SelectedIndex-1;var snapshot=s.Copy();
            if(!preview)Save();
            if(!snapshot.Active){host.Invalidate();Notify("보정 없음 · 저장 완료");return;}
            var data=await Task.Run(()=>new Filter(snapshot).Table());
            if(!closing&&snapshot.Json()==s.Json()&&index==Monitor.SelectedIndex-1)host.Start(data,index,preview);
        }catch(Exception e){Notify(e.Message);}
        finally{Root.IsHitTestVisible=true;busy=false;UpdateButtons();}
    }
    void UpdateButtons(){
        ApplyButton.Content=s.Active?"저장하고 적용":"보정 끄고 저장";
        ApplyButton.IsEnabled=!busy;PreviewButton.IsEnabled=s.Active&&!busy;
    }
    static TextBlock Text(string value,double size=14,bool bold=false){
        var t=new TextBlock{Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        if(bold)t.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        return t;
    }
    static TextBlock Note(string value){var t=Text(value,13);t.Opacity=.78;return t;}
    static StackPanel Box(params UIElement[] items){
        var b=new StackPanel{Spacing=12};foreach(var i in items)b.Children.Add(i);return b;
    }
    static StackPanel Row(params UIElement[] items){var b=Box(items);b.Orientation=Orientation.Horizontal;b.Spacing=8;return b;}
    static Border Card(params UIElement[] items)=>new Border{Style=(Style)Application.Current.Resources["Card"],Child=Box(items),VerticalAlignment=VerticalAlignment.Top};
    static Button Btn(string title,Action action,bool accent=false){
        var b=new Button{Content=title,VerticalAlignment=VerticalAlignment.Center};
        if(accent)b.Style=(Style)Application.Current.Resources["AccentButtonStyle"];
        b.Click+=(_,_)=>action();return b;
    }
    static ComboBox Choice(string[] items,int selected,Action<int> change,string name){
        var box=new ComboBox{ItemsSource=items,SelectedIndex=selected,HorizontalAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(box,name);
        box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0&&box.SelectedIndex!=selected){selected=box.SelectedIndex;change(selected);}};
        return box;
    }
    static FrameworkElement Range(string label,int value,int max,Action<int> change,int min=0,int step=1,string suffix="%"){
        var t=Text(label,14,true);var number=Text(value+suffix,15,true);number.HorizontalAlignment=HorizontalAlignment.Right;
        var top=new Grid();top.Children.Add(t);top.Children.Add(number);
        var slider=new Slider{Minimum=min,Maximum=max,StepFrequency=step,Value=value};
        AutomationProperties.SetName(slider,label);
        slider.ValueChanged+=(_,e)=>{int v=(int)e.NewValue;number.Text=v+suffix;change(v);};
        var box=Box(top,slider);box.Spacing=1;return box;
    }
    void Columns(FrameworkElement first,FrameworkElement other){
        split=new Grid{ColumnSpacing=16,RowSpacing=16};
        split.ColumnDefinitions.Add(new ColumnDefinition());
        split.ColumnDefinitions.Add(new ColumnDefinition());
        split.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});split.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        second=other;split.Children.Add(first);split.Children.Add(second);Body.Children.Add(split);ArrangeCards();
    }
    void ArrangeCards(){
        bool narrow=Dock.ActualWidth<650;
        Grid.SetRow(Actions,narrow?1:0);Grid.SetColumn(Actions,narrow?0:1);
        Actions.Margin=new Thickness(0,narrow?8:0,0,0);
        if(split==null)return;
        bool small=Body.ActualWidth<738;
        split.ColumnDefinitions[1].Width=new GridLength(small?0:Math.Clamp(Body.ActualWidth*.36,302,380));
        split.ColumnSpacing=small?0:16;
        Grid.SetColumn(second,small?0:1);Grid.SetRow(second,small?1:0);
    }
    void Build(){
        rendering?.Cancel();split=null;view=left=right=null;caption=null;Body.Children.Clear();
        Heading.Text=pageNames[page];UpdateButtons();
        switch(page){case 0: Home();break;case 1:Tests();break;case 2:Advanced();break;case 3:Help();break;}
        Render();
    }
    void Changed(){host.Invalidate();UpdateButtons();if(mode!=1&&page==0){mode=1;Build();}else Render();}
    void Rebuild(){host.Invalidate();Build();}
    void Home(){
        view=new Image{Stretch=Stretch.Uniform,MaxHeight=410,HorizontalAlignment=HorizontalAlignment.Stretch};
        view.Tapped+=(_,e)=>{
            if(s.preset!=0)return;
            var point=e.GetPosition(view);
            double k=Math.Min(view.ActualWidth/photo.W,view.ActualHeight/photo.H);
            int x=(int)Math.Floor((point.X-(view.ActualWidth-photo.W*k)/2)/k);
            int y=(int)Math.Floor((point.Y-(view.ActualHeight-photo.H*k)/2)/k);
            if(x<0||y<0||x>=photo.W||y>=photo.H)return;
            string hex="#"+(photo.Pixel((y*photo.W+x)*4).ToArgb()&0xffffff).ToString("X6");
            if(targetB)s.list[pairIndex].b=hex;else s.list[pairIndex].a=hex;
            targetB=!targetB;Rebuild();
        };
        caption=Note("이미지 준비 중");
        var modes=Row();
        foreach(var (label,i) in new[]{"원본","보정","변경 위치"}.Select((v,i)=>(v,i)))
            modes.Children.Add(Btn(label,()=>{mode=i;Build();},mode==i));
        var photos=new Grid{ColumnSpacing=8};
        for(int j=0;j<4;j++){
            int i=j;photos.ColumnDefinitions.Add(new ColumnDefinition());
            var b=Btn(new[]{"게임","인물","기구","지도"}[i],()=>{sampleIndex=i;photo=Photo.Sample(i);Build();},sampleIndex==i);
            if(thumbs[i]==null)thumbs[i]=Photo.Thumbnail(i);
            var title=Text((sampleIndex==i?"✓  ":"")+b.Content,13,true);
            title.HorizontalAlignment=HorizontalAlignment.Center;
            var tile=Box(new Border{CornerRadius=new CornerRadius(4),Child=new Image{Source=thumbs[i],Height=46,Stretch=Stretch.UniformToFill}},title);
            tile.Spacing=5;
            AutomationProperties.SetName(b,b.Content.ToString());
            b.Content=tile;b.Padding=new Thickness(5);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.HorizontalAlignment=HorizontalAlignment.Stretch;Grid.SetColumn(b,i);photos.Children.Add(b);
        }
        var toolbar=new Grid{RowDefinitions={new RowDefinition{Height=GridLength.Auto},new RowDefinition{Height=GridLength.Auto}}};
        var upload=Btn("내 사진 열기",async()=>await OpenPhoto());
        upload.HorizontalAlignment=HorizontalAlignment.Right;
        toolbar.Children.Add(modes);toolbar.Children.Add(upload);
        toolbar.SizeChanged+=(_,e)=>Grid.SetRow(upload,e.NewSize.Width<352?1:0);
        var imageCard=Card(toolbar,new Border{Child=view,CornerRadius=new CornerRadius(7),Background=new SolidColorBrush(Microsoft.UI.Colors.Black)},caption,photos);
        var type=Choice(["직접 색쌍 선택","적색약  ·  Protan","녹색약  ·  Deutan","청황색약  ·  Tritan"],s.preset,i=>{s.preset=i;mode=1;Rebuild();},"보정 유형");
        var settings=Box(Text("보정 유형",16,true),type);
        if(s.preset!=0){
            settings.Children.Add(Range("보정 강도",s.amount,100,v=>{s.amount=v;Changed();}));
            var toggle=new ToggleSwitch{Header="특정 색상만 보정",IsOn=s.opt.limited,OnContent="켜짐",OffContent="꺼짐"};
            toggle.Toggled+=(_,_)=>{s.opt.limited=toggle.IsOn;Changed();};
            settings.Children.Add(toggle);
            settings.Children.Add(Note("켜면 선택한 유형과 관련된 색상 대역만 바꿉니다."));
        }else Custom(settings);
        var start=Btn("숫자판으로 자동 설정",async()=>await Fit(),true);start.HorizontalAlignment=HorizontalAlignment.Stretch;
        Columns(imageCard,Box(Card(Text("내게 맞는 보정 찾기",17,true),Note("숫자를 읽고 답하면 유형과 강도를 비교합니다."),start),Card(settings),Note("설정 중에는 Windows 필터가 꺼집니다. 먼저 10초 미리보기로 확인하세요.")));
    }
    async Task OpenPhoto(){
        try{
            var picker=new FileOpenPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(this));
            foreach(var ext in new[]{".png",".jpg",".jpeg",".bmp"})picker.FileTypeFilter.Add(ext);
            var file=await picker.PickSingleFileAsync();if(file==null)return;
            using var stream=File.OpenRead(file.Path);photo=Photo.Read(stream);sampleIndex=-1;Build();
        }catch(Exception e){Notify(e.Message);}
    }
    async void Render(){
        rendering?.Cancel();rendering=new CancellationTokenSource();var token=rendering.Token;
        if(view==null&&left==null)return;
        try{
            var cfg=s.Copy();var p=photo;int kind=mode;
            await Task.Delay(36,token);
            if(view!=null){
                var result=await Task.Run(()=>p.Process(cfg,kind,false,token),token);
                if(token.IsCancellationRequested)return;
                view.Source=result.image.ImageSource();
                caption.Text=kind==0?"원본 이미지":(kind==2?"흰색으로 표시한 부분이 바뀝니다":"보정 미리보기")+$"   ·   변경 {result.count*100d/(p.W*p.H):0.00}%";
            }else{
                var images=await Task.Run(()=>(p.Process(cfg,0,true,token),p.Process(cfg,1,true,token)),token);
                if(token.IsCancellationRequested)return;
                left.Source=images.Item1.image.ImageSource();right.Source=images.Item2.image.ImageSource();
            }
        }catch(OperationCanceledException){}catch(Exception e){Notify(e.Message);}
    }
}
