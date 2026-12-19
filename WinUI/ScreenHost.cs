using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace ColorBetween;

// Only the invisible hotkey window, tray and click-through display layers use Win32/Forms.
sealed class ScreenHost : NativeWindow, IDisposable {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    readonly NotifyIcon tray = new(){Icon=SystemIcons.Application, Text="색 사이 · 꺼짐"};
    readonly List<Layer> layers=[], closing=[];
    readonly Stopwatch elapsed=new();
    readonly Microsoft.UI.Xaml.DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(120)};
    readonly Action<string> report;
    readonly Action open,hide;
    readonly bool registered;
    bool preview,shown,disposed;
    int monitor;
    byte[] table;
    public bool Running=>layers.Count>0;
    public bool Available=>registered;
    public Action ScreensChanged;
    public static string[] Screens()=>Screen.AllScreens.Select((s,i)=>$"화면 {i+1}   {s.Bounds.Width} × {s.Bounds.Height}"+(s.Primary?"   · 주 화면":"")).ToArray();
    public ScreenHost(Action<string> report,Action open,Action hide,Action exit,bool test){
        this.report=report;this.open=open;this.hide=hide;
        CreateHandle(new CreateParams{Caption="ColorBetween.HotKey"});
        registered=!test&&RegisterHotKey(Handle,90,0x4003,0x77);
        var menu=new ContextMenuStrip();
        menu.Items.Add("설정 열기",null,(_,_)=>ShowSettings());
        menu.Items.Add("필터 켜기 / 끄기",null,(_,_)=>Toggle());
        menu.Items.Add("즉시 해제",null,(_,_)=>Stop());
        menu.Items.Add("종료",null,(_,_)=>exit());
        tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>ShowSettings();
        tray.Visible=!test;
        timer.Tick+=(_,_)=>Poll();timer.Start();
    }
    public void ShowSettings(){if(Running)Stop();open();}
    public void Invalidate(){table=null;if(Running)Stop();}
    public void Toggle(){
        if(Running){Stop();return;}
        if(table==null){open();report("먼저 보정할 화면과 강도를 선택한 후 적용하세요.");return;}
        Start(table,monitor,false);
    }
    public void Start(byte[] data,int index,bool test){
        if(!registered){report("Ctrl + Alt + F8 사용 불가 · 기존 색 사이 앱을 트레이에서 종료한 뒤 다시 시작하세요.");return;}
        if(Running||closing.Count>0){report("이전 화면을 정리하고 있습니다. 잠시 후 다시 시도하세요.");return;}
        if(!test){table=data;monitor=index;}
        preview=test;shown=false;elapsed.Restart();
        try{
            var screens=Screen.AllScreens;
            if(index< -1||index>=screens.Length)throw new Exception("모니터를 다시 선택하세요.");
            for(int i=0;i<screens.Length;i++){
                if(index>=0&&i!=index)continue;
                var layer=new Layer(screens[i].Bounds);layers.Add(layer);layer.Begin(data);
            }
            tray.Text=preview?"색 사이 · 10초 미리보기":"색 사이 · 보정 중";
            hide();
        }catch(Exception e){Stop(e.Message);open();}
    }
    public void Stop(string message="필터 꺼짐"){
        bool restore=Running&&preview;
        foreach(var l in layers){l.Stop();closing.Add(l);}
        layers.Clear();tray.Text="색 사이 · 꺼짐";
        if(!disposed){report(message);if(restore)open();}
    }
    void Poll(){
        for(int i=closing.Count-1;i>=0;i--){
            if(closing[i].Worker?.IsAlive==true)continue;
            closing[i].Dispose();closing.RemoveAt(i);
        }
        if(!Running)return;
        var failed=layers.FirstOrDefault(l=>l.error!=null);
        if(failed!=null){Stop("출력 오류 · "+failed.error);open();return;}
        if(!shown){
            if(layers.All(l=>l.frames>0)){
                foreach(var l in layers)l.Reveal();
                shown=true;elapsed.Restart();
            }else if(elapsed.ElapsedMilliseconds>5000){Stop("화면 캡처 응답 없음");open();}
        }else if(layers.Any(l=>unchecked((uint)(Environment.TickCount-l.lastFrame))>5000)){
            Stop("5초간 새 화면이 없어 자동 해제했습니다.");open();
        }else if(preview&&elapsed.ElapsedMilliseconds>=10000)Stop("미리보기 종료 · 필터 꺼짐");
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312&&m.WParam.ToInt32()==90){Toggle();return;}
        if(m.Msg==0x7e||(m.Msg==0x218&&m.WParam.ToInt32()==4)){
            Invalidate();ScreensChanged?.Invoke();
        }
        base.WndProc(ref m);
    }
    public void Dispose(){
        disposed=true;timer.Stop();Stop();
        if(registered)UnregisterHotKey(Handle,90);
        tray.Visible=false;tray.Dispose();DestroyHandle();
        foreach(var l in closing){l.Worker?.Join(250);l.Dispose();}
    }
}
